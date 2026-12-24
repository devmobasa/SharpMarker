using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// What lies beneath a whole page: its board, a picture, or a frozen desktop. The images are those of the painter that paints the drawing over
/// it.
/// </summary>
internal sealed class BackdropPainter( ShapePainter shapes, IImageSource images )
{
    /// <summary>
    /// Where the board's origin lies on a canvas painting this view, in device pixels: the scale times the view's origin, worked out in single
    /// precision as the canvas does.
    /// </summary>
    internal static (double X, double Y) Placement( Viewport viewport, float scale ) =>
        (( float ) (scale * viewport.Origin.X), ( float ) (scale * viewport.Origin.Y));

    /// <summary>Whether an image's pixels are still on their way.</summary>
    internal bool IsPending( AssetId asset ) => images.IsPending( asset );

    /// <summary>
    /// Paints it at this view; paper is placed from <paramref name="origin"/> where the pixels painted into are kept and moved, and from the view
    /// otherwise.
    /// </summary>
    internal void Paint( SKCanvas canvas, Backdrop background, Viewport viewport, float scale, (double X, double Y)? origin = null )
    {
        using var canvasScope = new CanvasScope( canvas );
        canvas.Scale( scale );
        canvas.Translate( viewport.Origin.X, viewport.Origin.Y );
        canvas.Scale( viewport.Zoom );
        if ( background.Board is not null )
        {
            BoardPainter.Paint( canvas, background, origin: origin, tiles: shapes.Paper );
        }

        if ( ImageOf( background, viewport ) is { } id )
        {
            if ( shapes.BackgroundImage( id ) is null && IsPending( id ) )
            {
                canvas.Clear( background.Color is { } color ? RenderPrimitives.Color( color ) : SKColors.Transparent );

                return;
            }

            BoardPainter.PaintUnderlay( canvas, background, origin, shapes.Paper );
            shapes.PaintBackgroundImage( canvas, id, BoardPainter.ImageDestination( background.Picture, viewport ) );
        }
    }

    /// <summary>The picture or frozen desktop that lies beneath the page; none for a board or the live desktop.</summary>
    internal static AssetId? ImageOf( Backdrop background, Viewport viewport ) =>
        background.Picture?.Asset ?? (background.IsLive ? viewport.Frozen?.Asset : null);

    /// <summary>Paints a page's picture or frozen desktop over all of <paramref name="target"/>, in bands when it is large.</summary>
    internal void PaintImage( SKBitmap target, AssetId asset, Backdrop background, Viewport viewport, float scale, (double X, double Y) origin )
    {
        if ( shapes.BackgroundImage( asset ) is not { } decoded )
        {
            using var canvas = new SKCanvas( target );
            canvas.Clear( SKColors.Transparent );
            Paint( canvas, background, viewport, scale, origin );

            return;
        }

        var destination = BoardPainter.ImageDestination( background.Picture, viewport );
        RasterBands.Paint( target, canvas =>
        {
            canvas.Clear( SKColors.Transparent );
            canvas.Scale( scale );
            canvas.Translate( viewport.Origin.X, viewport.Origin.Y );
            canvas.Scale( viewport.Zoom );
            BoardPainter.PaintUnderlay( canvas, background, origin );
            using var paint = new SKPaint { Color = SKColors.White };
            ShapePainter.PaintDecodedImage( canvas, decoded, SKRect.Create( decoded.Width, decoded.Height ), destination, paint );
        } );
    }
}
