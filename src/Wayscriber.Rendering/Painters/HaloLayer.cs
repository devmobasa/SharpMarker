using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;

namespace Wayscriber.Rendering.Painters;

/// <summary>
/// The layers that translucent shapes cut their ink out of their halos in, so what lies beneath stays. A layer without bounds is as large as the
/// output, and clearing and blending one for every shape costs far more than the halos do.
/// </summary>
internal static class HaloLayer
{
    /// <summary>Where a halo stroked <paramref name="width"/> wide along <paramref name="halo"/>, or round a dot, paints.</summary>
    internal static SKRect Area( Shape shape, SKPath halo, Point2? dot, float width )
    {
        if ( dot is { } at )
        {
            return SKRect.Inflate( new( at.X, at.Y, at.X, at.Y ), width / 2, width / 2 );
        }

        var reach = ShapeStrokeBounds.StrokeReach( shape, width );

        return SKRect.Inflate( halo.Bounds, reach, reach );
    }

    /// <summary>Fills a halo and takes the ink's outline out of it, and out of whatever else the canvas shows there.</summary>
    internal static void DrawCut( SKCanvas canvas, SKPaint paint, SKPath halo, SKPath outline )
    {
        canvas.DrawPath( halo, paint );
        paint.BlendMode = SKBlendMode.DstOut;
        paint.Color = SKColors.Black;
        canvas.DrawPath( outline, paint );
    }

    /// <summary>
    /// Draws a cut halo in a layer that ends where the halo does but starts at the canvas's own origin. A layer that started at the halo's corner
    /// would be smaller, but it would round every edge another way, which shows by many levels where the thousands of contours of pressure ink
    /// overlap, and the stroke would no longer look like its kept image.
    /// </summary>
    internal static void DrawCutInLayer( SKCanvas canvas, SKPaint paint, SKPath halo, SKPath outline )
    {
        using var scope = new CanvasScope( canvas );
        var matrix = canvas.TotalMatrix;
        var device = matrix.MapRect( halo.Bounds );
        var layer = new SKRect( Math.Min( device.Left, 0 ), Math.Min( device.Top, 0 ), Math.Max( device.Right, 0 ), Math.Max( device.Bottom, 0 ) );

        canvas.ResetMatrix( );
        canvas.SaveLayer( layer, null );
        canvas.SetMatrix( matrix );
        DrawCut( canvas, paint, halo, outline );
    }
}
