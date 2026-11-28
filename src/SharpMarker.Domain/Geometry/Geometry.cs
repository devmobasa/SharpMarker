namespace SharpMarker.Domain;

internal static class Coordinate
{
    public const float EditingLimit = 1_000_000_000;

    public static bool Editable( float value ) => float.IsFinite( value ) && MathF.Abs( value ) <= EditingLimit;

    public static bool Editable( Point2 point ) => Editable( point.X ) && Editable( point.Y );

    public static bool Editable( Size2 size ) => Editable( size.Width ) && Editable( size.Height );

    public static bool Editable( Rect2 box ) => Editable( box.Left ) && Editable( box.Top ) && Editable( box.Right ) && Editable( box.Bottom );

    public static float Finite( float value, string name ) => float.IsFinite( value )
        ? value
        : throw new ArgumentOutOfRangeException( name, "Coordinates must be finite." );

    public static float Extent( float value, string name ) => Finite( value, name ) >= 0
        ? value
        : throw new ArgumentOutOfRangeException( name, "Sizes must be nonnegative." );
}

public readonly record struct Point2
{
    public float X { get; }

    public float Y { get; }

    public Point2( float x, float y )
    {
        X = Coordinate.Finite( x, nameof( x ) );
        Y = Coordinate.Finite( y, nameof( y ) );
    }

    public static Point2 operator +( Point2 point, Vector2 offset ) => new( point.X + offset.X, point.Y + offset.Y );

    public static Vector2 operator -( Point2 a, Point2 b ) => new( a.X - b.X, a.Y - b.Y );
}

public readonly record struct Vector2
{
    public float X { get; }

    public float Y { get; }

    public Vector2( float x, float y )
    {
        X = Coordinate.Finite( x, nameof( x ) );
        Y = Coordinate.Finite( y, nameof( y ) );
    }

    public float Length => ( float ) Math.Sqrt( ( double ) X * X + ( double ) Y * Y );

    public static Vector2 operator +( Vector2 a, Vector2 b ) => new( a.X + b.X, a.Y + b.Y );

    public static Vector2 operator *( Vector2 vector, float factor ) => new( vector.X * factor, vector.Y * factor );
}

public readonly record struct Size2
{
    public float Width { get; }

    public float Height { get; }

    public Size2( float width, float height )
    {
        Width = Coordinate.Extent( width, nameof( width ) );
        Height = Coordinate.Extent( height, nameof( height ) );
    }
}

/// <summary>Ordered, inclusive geometric bounds. Touching intersections retain their zero-size edge; disjoint intersections are null.</summary>
public readonly record struct Rect2
{
    public float Left { get; }

    public float Top { get; }

    public float Right { get; }

    public float Bottom { get; }

    public float Width => Right - Left;

    public float Height => Bottom - Top;

    public Point2 Center => new( ( float ) ((( double ) Left + Right) / 2), ( float ) ((( double ) Top + Bottom) / 2) );

    public bool IsEmpty => Width == 0 || Height == 0;

    public Rect2( float left, float top, float right, float bottom )
    {
        Left = Coordinate.Finite( left, nameof( left ) );
        Top = Coordinate.Finite( top, nameof( top ) );
        Right = Coordinate.Finite( right, nameof( right ) );
        Bottom = Coordinate.Finite( bottom, nameof( bottom ) );
        Coordinate.Extent( right - left, nameof( right ) );
        Coordinate.Extent( bottom - top, nameof( bottom ) );
    }

    public static Rect2 FromPoints( Point2 a, Point2 b ) => new( MathF.Min( a.X, b.X ), MathF.Min( a.Y, b.Y ), MathF.Max( a.X, b.X ), MathF.Max( a.Y, b.Y ) );

    public bool Contains( Point2 point ) => point.X >= Left && point.X <= Right && point.Y >= Top && point.Y <= Bottom;

    /// <summary>The other rectangle lies wholly inside this one, edges included.</summary>
    public bool Encloses( Rect2 other ) => other.Left >= Left && other.Right <= Right && other.Top >= Top && other.Bottom <= Bottom;

    public Rect2 Union( Rect2 other ) => new( MathF.Min( Left, other.Left ), MathF.Min( Top, other.Top ), MathF.Max( Right, other.Right ),
        MathF.Max( Bottom, other.Bottom ) );

    public Rect2? Intersect( Rect2 other )
    {
        var left = MathF.Max( Left, other.Left );
        var top = MathF.Max( Top, other.Top );
        var right = MathF.Min( Right, other.Right );
        var bottom = MathF.Min( Bottom, other.Bottom );

        return left <= right && top <= bottom ? new Rect2( left, top, right, bottom ) : null;
    }

    public Rect2 Translate( Vector2 delta ) => new( Left + delta.X, Top + delta.Y, Right + delta.X, Bottom + delta.Y );

    public Rect2 Inflate( float amount ) => new( Left - amount, Top - amount, Right + amount, Bottom + amount );
}
