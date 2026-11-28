using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

internal static partial class ToolbarIcons
{
    private static void DrawFill( IconGeometry canvas, SKPaint ink )
    {
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 5, 12 );
            path.LineTo( 12, 5 );
            path.LineTo( 19, 12 );
            path.LineTo( 12, 19 );
        }, close: true );

        Polyline( canvas, ink, 12, 5, 16, 9 );
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 20, 15 );
            path.CubicTo( 21.2f, 16.5f, 22, 17.7f, 22, 18.8f );
            path.CubicTo( 22, 19.9f, 21.1f, 20.8f, 20, 20.8f );
            path.CubicTo( 18.9f, 20.8f, 18, 19.9f, 18, 18.8f );
            path.CubicTo( 18, 17.7f, 18.8f, 16.5f, 20, 15 );
        }, close: true );
    }

    private static void DrawStyles( IconGeometry canvas, SKPaint ink )
    {
        // An artist's palette: saved styles and colour palettes live behind this button.
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 12, 3.5f );
            path.CubicTo( 6.75f, 3.5f, 3.5f, 7.4f, 3.5f, 12 );
            path.CubicTo( 3.5f, 16.7f, 7.3f, 20.5f, 12, 20.5f );
            path.CubicTo( 13.4f, 20.5f, 14, 19.6f, 13.6f, 18.4f );
            path.CubicTo( 13.1f, 17, 13.9f, 15.6f, 15.5f, 15.6f );
            path.LineTo( 17.2f, 15.6f );
            path.CubicTo( 19.1f, 15.6f, 20.5f, 14.2f, 20.5f, 12.2f );
            path.CubicTo( 20.5f, 7.3f, 16.7f, 3.5f, 12, 3.5f );
        }, close: true );

        Dot( canvas, ink, 8, 11.5f, 1.4f );
        Dot( canvas, ink, 11.5f, 7.8f, 1.4f );
        Dot( canvas, ink, 16, 9.6f, 1.4f );
        Dot( canvas, ink, 8.6f, 16, 1.4f );
    }

    private static void DrawCopy( IconGeometry canvas, SKPaint ink )
    {
        // The back sheet stops where the front one covers it.
        Polyline( canvas, ink, 8.5f, 7.5f, 8.5f, 3.5f,
            20, 3.5f, 20, 15.5f, 16, 15.5f );

        canvas.DrawRoundRect( 4, 7.5f, 12, 13, 1.5f, 1.5f,
            ink );
    }

    private static void DrawPaste( IconGeometry canvas, SKPaint ink )
    {
        canvas.DrawRoundRect( 5, 4.5f, 14, 16.5f, 2, 2,
            ink );

        canvas.DrawRoundRect( 9, 2.5f, 6, 4, 1, 1,
            ink );

        Polyline( canvas, ink, 8.5f, 11.5f, 15.5f, 11.5f );
        Polyline( canvas, ink, 8.5f, 15.5f, 13, 15.5f );
    }

    private static void DrawEyedropper( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 7.2f, 16.8f, 15.2f, 8.8f );
        Polyline( canvas, ink, 12.2f, 7.8f, 16.2f, 11.8f );
        Stroke( canvas, ink, path =>
        {
            path.MoveTo( 4.5f, 19.5f );
            path.LineTo( 8.6f, 17.8f );
            path.LineTo( 6.2f, 15.4f );
        }, close: true );

        canvas.DrawCircle( 17.6f, 6.4f, 3, ink );
    }

    private static void DrawClear( IconGeometry canvas, SKPaint ink )
    {
        Polyline( canvas, ink, 4, 6, 20, 6 );
        Polyline( canvas, ink, 9, 6, 9, 4,
            15, 4, 15, 6 );

        Polyline( canvas, ink, 6.5f, 6, 7.3f, 20,
            16.7f, 20, 17.5f, 6 );

        Polyline( canvas, ink, 10, 10, 10, 16 );
        Polyline( canvas, ink, 14, 10, 14, 16 );
    }
}
