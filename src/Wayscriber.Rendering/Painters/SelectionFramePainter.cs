using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Rendering.Painters;

internal static class SelectionFramePainter
{
    /// <summary>
    /// The frame around the whole selection with the line to its rotate handle. With a box around each of several objects the shared frame
    /// is dashed as one closed path, so dashes continue around the corners and the boxes stand out.
    /// </summary>
    internal static void Paint( SKCanvas canvas, SKPaint paint, SKColor accent, SelectionFrameVisual selection )
    {
        paint.Style = SKPaintStyle.Stroke;
        paint.Color = accent;
        paint.StrokeWidth = 1;
        if ( selection.Objects.IsEmpty )
        {
            Box( canvas, paint, selection.TopLeft, selection.TopRight, selection.BottomRight, selection.BottomLeft );
        }
        else
        {
            paint.PathEffect = ChromePainter.FrameDash;
            SharedBox( canvas, paint, selection );
            paint.PathEffect = null;
        }

        foreach ( var outline in selection.Objects )
        {
            if ( !canvas.QuickReject( Bounds( outline ) ) )
            {
                Box( canvas, paint, outline.TopLeft, outline.TopRight, outline.BottomRight, outline.BottomLeft );
            }
        }

        if ( selection.RotateHandle is { } handle )
        {
            var top = new Point2( (selection.TopLeft.X + selection.TopRight.X) / 2, (selection.TopLeft.Y + selection.TopRight.Y) / 2 );
            Line( canvas, paint, top, handle );
        }
    }

    private static void SharedBox( SKCanvas canvas, SKPaint paint, SelectionFrameVisual selection )
    {
        using var builder = new SKPathBuilder( );
        builder.MoveTo( selection.TopLeft.X, selection.TopLeft.Y );
        builder.LineTo( selection.TopRight.X, selection.TopRight.Y );
        builder.LineTo( selection.BottomRight.X, selection.BottomRight.Y );
        builder.LineTo( selection.BottomLeft.X, selection.BottomLeft.Y );
        builder.Close( );
        using var path = builder.Detach( );
        canvas.DrawPath( path, paint );
    }

    private static SKRect Bounds( SelectionOutline outline )
    {
        var left = MathF.Min( MathF.Min( outline.TopLeft.X, outline.TopRight.X ), MathF.Min( outline.BottomRight.X, outline.BottomLeft.X ) );
        var top = MathF.Min( MathF.Min( outline.TopLeft.Y, outline.TopRight.Y ), MathF.Min( outline.BottomRight.Y, outline.BottomLeft.Y ) );
        var right = MathF.Max( MathF.Max( outline.TopLeft.X, outline.TopRight.X ), MathF.Max( outline.BottomRight.X, outline.BottomLeft.X ) );
        var bottom = MathF.Max( MathF.Max( outline.TopLeft.Y, outline.TopRight.Y ), MathF.Max( outline.BottomRight.Y, outline.BottomLeft.Y ) );

        return new( left - 1, top - 1, right + 1, bottom + 1 );
    }

    private static void Box( SKCanvas canvas, SKPaint paint, Point2 topLeft, Point2 topRight, Point2 bottomRight, Point2 bottomLeft )
    {
        Line( canvas, paint, topLeft, topRight );
        Line( canvas, paint, topRight, bottomRight );
        Line( canvas, paint, bottomRight, bottomLeft );
        Line( canvas, paint, bottomLeft, topLeft );
    }

    private static void Line( SKCanvas canvas, SKPaint paint, Point2 start, Point2 end ) => canvas.DrawLine( start.X, start.Y, end.X, end.Y, paint );
}
