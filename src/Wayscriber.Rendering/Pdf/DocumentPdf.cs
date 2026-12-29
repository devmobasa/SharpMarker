using System.Collections.Immutable;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering.Painters;

namespace Wayscriber.Rendering;

/// <summary>A scene as a page, with the view it is shown in: the screen's size, and for a board where it has been moved to.</summary>
public sealed record PdfPage( Scene Scene, Backdrop Backdrop, Viewport View )
{
    public IReadOnlyDictionary<string, string>? LabelValues { get; init; }
}

/// <summary>
/// Scenes as a PDF, one page each, a logical pixel to a point. A page shows its scene at 100%: a board where it has been moved to, grown to
/// take in anything drawn beyond the screen; a transparent or image scene the screen's area. Shapes, text and images stay vectors and
/// embedded images, so the page is sharp at any size. A scene with a redaction is drawn as a picture instead, so nothing the redaction
/// covers survives in the file.
/// </summary>
public static partial class DocumentPdf
{
    /// <summary>The longest side a page may have, in points; PDF readers refuse larger pages.</summary>
    internal const float MaxSide = 14_400;

    /// <summary>Room left around what is drawn when a board page grows to take it in.</summary>
    internal const float Margin = 24;

    /// <summary>
    /// The rasters a picture page holds at once, each its size: the picture, the composer's retained copy, a background image's backdrop,
    /// the image the PDF is given and the copy Skia writes it through. A blur or pixelate redaction's filter buffers come on top.
    /// </summary>
    private const int PictureRasters = 5;

    /// <param name="rasterScale">Pixels per point for a page drawn as a picture: the output's own, so it is as sharp as the screen.</param>
    public static byte[] Render( IReadOnlyList<PdfPage> pages, string title, float rasterScale, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        Func<AssetId, AssetInfo?> metadata, DateTimeOffset now, ReadOnlyMemory<byte>? primaryFont = null, CancellationToken stop = default,
        InkColors? colors = null, PdfExportOptions? options = null, Action<int, int>? progress = null ) =>
        Render( pages, title, rasterScale, assets, metadata, now,
        primaryFont, stop, PdfImages.DefaultBudget, colors, options, progress );

    /// <param name="budget">The most decoded and raster bytes the document holds at once.</param>
    internal static byte[] Render( IReadOnlyList<PdfPage> pages, string title, float rasterScale, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        Func<AssetId, AssetInfo?> metadata, DateTimeOffset now, ReadOnlyMemory<byte>? primaryFont, CancellationToken stop, long budget,
        InkColors? colors = null, PdfExportOptions? options = null, Action<int, int>? progress = null )
    {
        colors ??= InkColors.AsDrawn;
        options ??= PdfExportOptions.Default;
        if ( pages.Count == 0 )
        {
            throw new ArgumentException( "A PDF needs at least one page", nameof( pages ) );
        }

        using var stream = new MemoryStream( );
        using var text = new SkiaTextLayoutEngine( primaryFont );

        // The painter borrows the document's images, which outlive each page, so a picture several pages share is embedded once.
        using var images = new PdfImages( assets, stop, budget );
        using var painter = new ShapePainter( text, new ImageSource( assets, borrowed: images.Decoded ), stop: stop ) { Pdf = images, Colors = colors };
        var document = SKDocument.CreatePdf( stream, new SKDocumentPdfMetadata
        {
            Title = title,
            Creator = "Wayscriber",
            Producer = "Wayscriber",
            Creation = now.UtcDateTime,
            Modified = now.UtcDateTime,

            // What the PDF cannot draw as vectors, such as a soft shadow, it draws as pixels at this density.
            RasterDpi = 216,

            // Images stay lossless: a screenshot or a drawing would show a JPEG's artefacts.
            EncodingQuality = 101
        } ) ??
                       throw new InvalidOperationException( "PDF output is unavailable" );

        try
        {
            var last = LastPages( pages, colors, stop );
            for ( var index = 0; index < pages.Count; index++ )
            {
                var page = pages[index];
                stop.ThrowIfCancellationRequested( );
                var layout = PdfPageLayout.Resolve( page, painter, options );
                var canvas = document.BeginPage( layout.Size.Width, layout.Size.Height );
                PaintLayout( canvas, page, layout, rasterScale, painter, images, metadata, text, stop, colors, options, index, pages.Count );

                document.EndPage( );
                progress?.Invoke( index + 1, pages.Count );
                RetireAfter( images, last, index );
            }

            document.Close( );
        }
        catch
        {
            document.Abort( );

            throw;
        }
        finally
        {
            document.Dispose( );
        }

        stop.ThrowIfCancellationRequested( );

        return stream.ToArray( );
    }

    /// <summary>The page after which each image is shown no more, so its pixels go once the file holds what it needs of them.</summary>
    internal static Dictionary<AssetId, int> LastPages( IReadOnlyList<PdfPage> pages, InkColors colors, CancellationToken stop )
    {
        var kinds = KindCatalog.Create( );
        var last = new Dictionary<AssetId, int>( );
        for ( var index = 0; index < pages.Count; index++ )
        {
            stop.ThrowIfCancellationRequested( );
            foreach ( var asset in Shown( pages[index], kinds, colors ) )
            {
                last[asset] = index;
            }
        }

        return last;
    }

    /// <summary>Lets go of the images that no page after the one at <paramref name="index"/> shows.</summary>
    internal static void RetireAfter( PdfImages images, Dictionary<AssetId, int> last, int index ) => images.Retire( last
        .Where( pair => pair.Value == index )
        .Select( pair => pair.Key ) );

    /// <summary>Shared vector export path, flattening before serialization whenever source pixels must be hidden.</summary>
    internal static void PaintPage( SKCanvas canvas, PdfPage page, float rasterScale, ShapePainter painter, PdfImages images,
        Func<AssetId, AssetInfo?> metadata, SkiaTextLayoutEngine text, CancellationToken stop, InkColors colors, SKMatrix toPage, bool picture = false )
    {
        var kinds = KindCatalog.Create( );
        if ( picture || colors.Mapping is not null || AsPicture( page.Scene, painter, kinds, toPage, images.Page ) )
        {
            Picture( canvas, page.Scene, page.Backdrop, page.View, rasterScale, images, Shown( page, kinds, colors ), metadata, text, stop, colors );
        }
        else
        {
            Vectors( canvas, painter, page.Scene, page.Backdrop, page.View );
        }
    }

    /// <summary>
    /// What a page shows, as a view of the scene: the screen's area where the scene stands, and for a board also anything drawn beyond it,
    /// with a margin.
    /// </summary>
    internal static Viewport Area( PdfPage page, ShapePainter painter )
    {
        var view = page.View;
        var screen = new Rect2( view.Offset.X, view.Offset.Y, view.Offset.X + view.Size.Width, view.Offset.Y + view.Size.Height );
        if ( page.Backdrop.Board is null || page.Scene.Shapes.IsEmpty )
        {
            return new Viewport( view.Size ) with { Offset = view.Offset };
        }

        var drawn = page
            .Scene.Shapes.Select( painter.PaintedBounds )
            .Aggregate( ( left, right ) => left.Union( right ) );

        painter.Forget( );
        var grown = screen.Union( drawn.Inflate( Margin ) );

        // Whole points, which the PDF keeps exactly.
        var area = screen.Union( drawn ) == screen
            ? screen
            : new Rect2( MathF.Floor( grown.Left ), MathF.Floor( grown.Top ), MathF.Ceiling( grown.Right ), MathF.Ceiling( grown.Bottom ) );

        return new Viewport( new( area.Width, area.Height ) ) with { Offset = new( area.Left, area.Top ) };
    }

    /// <summary>
    /// Whether a page is drawn as one picture: a redaction must leave nothing it covers in the file, and a rotated image reaching past the
    /// page cannot be cut to it, as an upright one is. The image is measured on the page as the PDF has it, through
    /// <paramref name="toPage"/>, against its rounded size.
    /// </summary>
    private static bool AsPicture( Scene scene, ShapePainter painter, ShapeKindRegistry kinds, SKMatrix toPage, SKRect page )
    {
        if ( scene.Shapes.Any( RedactionKind.Hides ) )
        {
            return true;
        }

        var past = scene.Shapes.Any( shape => shape.Placement.Rotation != 0 &&
                                              kinds
                                                  .For( shape )
                                                  .Capabilities.HasFlag( ShapeCapabilities.Image ) &&
                                              toPage.MapRect( RenderPrimitives.Rect( painter.PaintedBounds( shape ) ) ) is var drawn &&
                                              (drawn.Left < page.Left || drawn.Top < page.Top || drawn.Right > page.Right || drawn.Bottom > page.Bottom) );

        painter.Forget( );

        return past;
    }

    /// <summary>The images a scene shows: its picture and its image objects.</summary>
    private static IEnumerable<AssetId> Images( Scene scene, ShapeKindRegistry kinds ) =>
        (scene.Background is ImageBackground picture ? [picture.Asset] : Enumerable.Empty<AssetId>( )).Concat( scene.Shapes.SelectMany( shape => kinds
            .For( shape )
            .Inspect( shape, NoAssets )
            .Assets ) );

    /// <summary>
    /// The images a page shows, and the frozen desktop its text halos read over a live page, as the screen shows them, so a picture page
    /// counts that desktop against the budget before it sizes its rasters, and the halos decode nothing the budget has not admitted.
    /// </summary>
    private static IEnumerable<AssetId> Shown( PdfPage page, ShapeKindRegistry kinds, InkColors colors ) =>
        HaloDesktop( page, colors ) is { } desktop ? Images( page.Scene, kinds ).Append( desktop ) : Images( page.Scene, kinds );

    /// <summary>The frozen desktop a live page's haloed text reads when text halos read the background; none otherwise.</summary>
    private static AssetId? HaloDesktop( PdfPage page, InkColors colors )
    {
        if ( colors is not { TextHaloOverBackground: true, Desktop.Frozen: { } frozen } || !page.Backdrop.IsLive )
        {
            return null;
        }

        return page.Scene.Shapes.Any( ShapePainter.HasTextHalo ) ? frozen.Asset : null;
    }

    private static readonly ImmutableDictionary<AssetId, AssetInfo> NoAssets = ImmutableDictionary<AssetId, AssetInfo>.Empty;

    private static void Vectors( SKCanvas canvas, ShapePainter painter, Scene scene, Backdrop backdrop, Viewport view )
    {
        var background = painter.Colors.Shown( backdrop );
        painter.PaintOver( background, view );
        using ( new CanvasScope( canvas ) )
        {
            canvas.Translate( view.Origin.X, view.Origin.Y );
            if ( background.Board is not null )
            {
                BoardPainter.Paint( canvas, background );
            }
            else if ( background.Picture is { Frame: { } frame } image )
            {
                BoardPainter.Paint( canvas, background );
                painter.PaintBackgroundImage( canvas, image.Asset, RenderPrimitives.Rect( frame ) );
            }
        }

        try
        {
            var nodes = ImmutableArray.CreateBuilder<DisplayNode>( scene.Shapes.Length );
            foreach ( var shape in scene.Shapes )
            {
                nodes.Add( new( new( NodeLayer.Document, LocalNames.Page, 0, shape.Id ), painter.PaintedBounds( shape ), NodeSpace.World, shape ) );
            }

            painter.PaintDocument( canvas, new( nodes.MoveToImmutable( ), null ), view );
        }
        finally
        {
            painter.Forget( );
        }
    }

    /// <summary>
    /// A page drawn as one picture at <paramref name="scale"/> pixels per point, as sharp as the pixel limit and the images' budget allow:
    /// its rasters count against the budget while they live, and a page whose smallest picture would pass it refuses the export.
    /// </summary>
    private static void Picture( SKCanvas canvas, Scene scene, Backdrop backdrop, Viewport view, float scale, PdfImages images, IEnumerable<AssetId> shown,
        Func<AssetId, AssetInfo?> metadata, SkiaTextLayoutEngine text, CancellationToken stop, InkColors colors )
    {
        // Its images first, so the rasters get what the budget leaves of them.
        foreach ( var asset in shown )
        {
            images.Decoded( asset );
        }

        int Height( int across ) => Math.Max( 1, ( int ) MathF.Round( view.Size.Height * (across / view.Size.Width), MidpointRounding.AwayFromZero ) );

        long Needs( int across ) => ( long ) across * Height( across ) * 4 * PictureRasters +
                                    scene.Shapes.Sum( shape => RedactionFilter.FilterBytes( shape, across / view.Size.Width ) );

        var pixels = MathF.Min( DocumentRaster.MaxPixels, MathF.Max( 0, images.Available ) / (4f * PictureRasters) );
        var limit = MathF.Sqrt( pixels / (view.Size.Width * view.Size.Height) );
        scale = MathF.Max( 1 / MathF.Max( view.Size.Width, view.Size.Height ), MathF.Min( scale, limit ) );
        var width = Math.Max( 1, ( int ) MathF.Floor( view.Size.Width * scale ) );

        // The whole pixels and the filters' buffers must fit, not the estimate: narrower until they do, or refused at one pixel.
        while ( Needs( width ) > images.Available && width > 1 )
        {
            var shrink = MathF.Sqrt( MathF.Max( 0, images.Available ) / ( float ) Needs( width ) );
            width = Math.Clamp( ( int ) MathF.Floor( width * shrink ), 1, width - 1 );
        }

        var height = Height( width );
        using var reserved = images.Reserve( Needs( width ) );

        // It borrows the document's images too, so a picture page decodes nothing again and stays within the budget.
        using var bitmap = DocumentRaster.Bitmap( scene, backdrop, view, width, height, _ => null,
            metadata, text, antialiasing: true, stop, colors, images.Decoded );

        bitmap.SetImmutable( );
        using var image = SKImage.FromBitmap( bitmap );
        using var paint = new SKPaint( );
        canvas.DrawImage( image, SKRect.Create( view.Size.Width, view.Size.Height ), new SKSamplingOptions( SKFilterMode.Linear ), paint );
    }
}

file static class LocalNames
{
    internal const string Page = "page";
}
