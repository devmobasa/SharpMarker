using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>The polygon tools' own outlines, so the Shapes button and fly-out can tell them apart.</summary>
internal static partial class ToolbarIcons
{
    private static void DrawTriangle( IconGeometry canvas, SKPaint ink ) => Stroke( canvas, ink, builder =>
    {
        builder.MoveTo( 12, 4 );
        builder.LineTo( 21, 20 );
        builder.LineTo( 3, 20 );
    }, close: true );

    private static void DrawParallelogram( IconGeometry canvas, SKPaint ink ) => Stroke( canvas, ink, builder =>
    {
        builder.MoveTo( 8, 5 );
        builder.LineTo( 22, 5 );
        builder.LineTo( 16, 19 );
        builder.LineTo( 2, 19 );
    }, close: true );

    private static void DrawRhombus( IconGeometry canvas, SKPaint ink ) => Stroke( canvas, ink, builder =>
    {
        builder.MoveTo( 12, 3 );
        builder.LineTo( 21, 12 );
        builder.LineTo( 12, 21 );
        builder.LineTo( 3, 12 );
    }, close: true );

    /// <summary>An uneven outline with its corners marked, as a freeform polygon is placed one click at a time.</summary>
    private static void DrawFreeformPolygon( IconGeometry canvas, SKPaint ink )
    {
        Stroke( canvas, ink, builder =>
        {
            builder.MoveTo( 4, 9 );
            builder.LineTo( 13, 4 );
            builder.LineTo( 20, 11 );
            builder.LineTo( 15, 20 );
            builder.LineTo( 7, 17 );
        }, close: true );

        Dot( canvas, ink, 4, 9, 1.8f );
        Dot( canvas, ink, 13, 4, 1.8f );
        Dot( canvas, ink, 20, 11, 1.8f );
        Dot( canvas, ink, 15, 20, 1.8f );
        Dot( canvas, ink, 7, 17, 1.8f );
    }
}
