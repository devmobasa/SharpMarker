using SharpMarker.Domain;

namespace SharpMarker.TestSupport;

/// <summary>The shapes that redacted test pages are made of besides their redactions.</summary>
internal static class RedactedShapes
{
    public static readonly Rgba Dark = new( 25, 25, 35 );

    public static readonly Rgba Light = new( 245, 245, 240 );

    private const float InkWidth = 6;

    private const float TextSize = 16;

    /// <summary>How far a stroke bends away from the straight line between its ends.</summary>
    private const float Bend = 14;

    public static StrokeShape Stroke( Point2 from, Point2 to, Rgba color ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( from, 0 ),
        Style = Ink( color ),
        Points = [new( 0, 0 ), new( (to.X - from.X) / 2, (to.Y - from.Y) / 2 + Bend ), new( to.X - from.X, to.Y - from.Y )]
    };

    public static StrokeShape PressureStroke( Point2 from, Point2 to, Rgba color ) => Stroke( from, to, color ) with { Pressure = [0.4f, 1, 0.6f] };

    public static TextShape Text( Point2 at, string text, Rgba color, float size = TextSize ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( at, 0 ),
        Style = Ink( color ),
        Text = text,
        TextStyle = new( "Sans", size, Halo: true )
    };

    public static ImageShape Image( Point2 at, Size2 size ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( at, 0 ),
        Style = Ink( Dark ),
        Size = size,
        Asset = RedactedPage.TilePicture
    };

    public static RectangleShape Box( Point2 at, Size2 size, Rgba color ) => new( )
    {
        Id = ShapeId.New( ),
        Placement = new( at, 0 ),
        Style = Ink( color ) with { Fill = color },
        Size = size
    };

    private static Style Ink( Rgba color ) => new( color, InkWidth, null, 1, LineCap.Round, LineJoin.Round );
}
