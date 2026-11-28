using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering;

public static partial class DocumentPdf
{
    /// <summary>A PNG of exactly the page area and flattened content used by PDF export, including its paper and labels.</summary>
    public static byte[] Picture( PdfPage page, float rasterScale, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        Func<AssetId, AssetInfo?> metadata, CancellationToken stop, InkColors? colors = null, PdfExportOptions? options = null,
        int index = 0, int count = 1 )
    {
        colors ??= InkColors.AsDrawn;
        options ??= PdfExportOptions.Default;
        stop.ThrowIfCancellationRequested( );
        using var text = new SkiaTextLayoutEngine( );
        using var images = new PdfImages( assets, stop );
        using var painter = new ShapePainter( text, new ImageSource( assets, borrowed: images.Decoded ), stop: stop ) { Colors = colors };
        var layout = PdfPageLayout.Resolve( page, painter, options );
        var scale = MathF.Min( rasterScale, MathF.Sqrt( DocumentRaster.MaxPixels / (layout.Size.Width * layout.Size.Height) ) );
        var width = Math.Max( 1, ( int ) MathF.Floor( layout.Size.Width * scale ) );
        var height = Math.Max( 1, ( int ) MathF.Floor( layout.Size.Height * scale ) );
        using var bitmap = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( bitmap );
        canvas.Clear( SKColors.Transparent );
        canvas.Scale( width / layout.Size.Width, height / layout.Size.Height );
        PaintLayout( canvas, page, layout, scale, painter, images, metadata, text, stop, colors, options, index, count, picture: true );
        stop.ThrowIfCancellationRequested( );
        using var image = SKImage.FromBitmap( bitmap );
        using var png = image.Encode( SKEncodedImageFormat.Png, 100 );

        return png.ToArray( );
    }

    private static void PaintLayout( SKCanvas canvas, PdfPage page, PdfPageLayout layout, float rasterScale, ShapePainter painter, PdfImages images,
        Func<AssetId, AssetInfo?> metadata, SkiaTextLayoutEngine text, CancellationToken stop, InkColors colors, PdfExportOptions options,
        int index, int count, bool picture = false )
    {
        var view = layout.Source;
        using ( new CanvasScope( canvas ) )
        {
            if ( layout.Destination != new Rect2( 0, 0, layout.Size.Width, layout.Size.Height ) )
            {
                canvas.ClipRect( RenderPrimitives.Rect( layout.Destination ) );
            }

            // The page as the PDF has it, in canvas units: PDF rounds its size to its soft-effect density.
            images.Page = canvas.DeviceClipBounds;
            canvas.Translate( layout.Destination.Left, layout.Destination.Top );
            canvas.Scale( layout.Scale );
            var toPage = canvas.TotalMatrix.PreConcat( SKMatrix.CreateTranslation( view.Origin.X, view.Origin.Y ) );
            PaintPage( canvas, page with { View = view }, rasterScale * layout.Scale, painter, images, metadata, text, stop, colors, toPage, picture );
        }

        PdfPageLabels.Paint( canvas, text, page, index, count, layout.Size, options );
    }
}
