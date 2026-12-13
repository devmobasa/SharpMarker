using System.Globalization;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>
/// Scenes as SVG files, one per page, a logical pixel to a user unit, drawn as the PDF draws them: shapes stay paths and embedded images, and a page
/// with a redaction, or shown through a colour profile, is one picture, so nothing a redaction covers survives in the file. Text is drawn as paths,
/// so a file looks the same without the font.
/// </summary>
public static class DocumentSvg
{
    public static IReadOnlyList<byte[]> Render( IReadOnlyList<PdfPage> pages, float rasterScale, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        Func<AssetId, AssetInfo?> metadata, ReadOnlyMemory<byte>? primaryFont = null, CancellationToken stop = default, InkColors? colors = null,
        Action<int, int>? progress = null ) => Render( pages, rasterScale, assets, metadata, primaryFont, stop, PdfImages.DefaultBudget, colors, progress );

    /// <param name="budget">The most decoded and raster bytes the export holds at once.</param>
    internal static IReadOnlyList<byte[]> Render( IReadOnlyList<PdfPage> pages, float rasterScale, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        Func<AssetId, AssetInfo?> metadata, ReadOnlyMemory<byte>? primaryFont, CancellationToken stop, long budget, InkColors? colors = null,
        Action<int, int>? progress = null )
    {
        colors ??= InkColors.AsDrawn;
        var files = new List<byte[]>( pages.Count );
        using var text = new SkiaTextLayoutEngine( primaryFont ) { OutlinesText = true };

        // As in a PDF, the pages share decoded images, so a picture several pages show is decoded once, and goes after the last page that shows it.
        using var images = new PdfImages( assets, stop, budget );
        using var painter = new ShapePainter( text, new ImageSource( assets, borrowed: images.Decoded ), stop: stop ) { Pdf = images, Colors = colors };
        var last = DocumentPdf.LastPages( pages, colors, stop );
        for ( var index = 0; index < pages.Count; index++ )
        {
            stop.ThrowIfCancellationRequested( );
            files.Add( Page( pages[index], rasterScale, painter, images, metadata, text, stop, colors ) );
            progress?.Invoke( files.Count, pages.Count );
            DocumentPdf.RetireAfter( images, last, index );
        }

        return files;
    }

    /// <summary>A page with a glyph without an outline, such as a colour emoji, is drawn again as one picture, so nothing silently goes missing.</summary>
    private static byte[] Page( PdfPage page, float rasterScale, ShapePainter painter, PdfImages images, Func<AssetId, AssetInfo?> metadata,
        SkiaTextLayoutEngine text, CancellationToken stop, InkColors colors )
    {
        text.ForgetMissedOutline( );
        var file = Page( page, rasterScale, painter, images, metadata, text, stop, colors, picture: false );

        return text.MissedOutline ? Page( page, rasterScale, painter, images, metadata, text, stop, colors, picture: true ) : file;
    }

    private static byte[] Page( PdfPage page, float rasterScale, ShapePainter painter, PdfImages images, Func<AssetId, AssetInfo?> metadata,
        SkiaTextLayoutEngine text, CancellationToken stop, InkColors colors, bool picture )
    {
        var view = DocumentPdf.Area( page, painter );
        var bounds = SKRect.Create( view.Size.Width, view.Size.Height );
        images.Page = bounds;
        using var stream = new MemoryStream( );
        using ( var canvas = SKSvgCanvas.Create( bounds, stream ) )
        {
            if ( canvas is null )
            {
                throw new InvalidOperationException( "SVG output is unavailable" );
            }

            var toPage = SKMatrix.CreateTranslation( view.Origin.X, view.Origin.Y );
            DocumentPdf.PaintPage( canvas, page with { View = view }, rasterScale, painter, images, metadata, text, stop, colors, toPage, picture );
        }

        stop.ThrowIfCancellationRequested( );
        stream.Position = 0;
        var xml = XElement.Load( stream );
        xml.SetAttributeValue( LocalNames.ViewBox, string.Create( CultureInfo.InvariantCulture, $"0 0 {view.Size.Width} {view.Size.Height}" ) );

        // Reuse the canvas buffer for the adjusted XML without an intermediate UTF-16 string.
        stream.SetLength( 0 );
        var settings = new XmlWriterSettings { Encoding = new UTF8Encoding( false ), OmitXmlDeclaration = true };

        using ( var writer = XmlWriter.Create( stream, settings ) )
        {
            xml.WriteTo( writer );
        }

        return stream.ToArray( );
    }
}

file static class LocalNames
{
    internal const string ViewBox = "viewBox";
}
