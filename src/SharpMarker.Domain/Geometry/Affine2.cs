namespace SharpMarker.Domain;

/// <summary>Row-vector convention: x'=M11*x+M21*y+Dx, y'=M12*x+M22*y+Dy. Then applies this transform before its argument.</summary>
public readonly record struct Affine2
{
    public float M11 { get; }

    public float M12 { get; }

    public float M21 { get; }

    public float M22 { get; }

    public float Dx { get; }

    public float Dy { get; }

    public Affine2( float m11, float m12, float m21, float m22, float dx, float dy )
    {
        M11 = Coordinate.Finite( m11, nameof( m11 ) );
        M12 = Coordinate.Finite( m12, nameof( m12 ) );
        M21 = Coordinate.Finite( m21, nameof( m21 ) );
        M22 = Coordinate.Finite( m22, nameof( m22 ) );
        Dx = Coordinate.Finite( dx, nameof( dx ) );
        Dy = Coordinate.Finite( dy, nameof( dy ) );
    }

    public static Affine2 Identity => new( 1, 0, 0, 1, 0, 0 );

    public static Affine2 Translation( Vector2 offset ) => new( 1, 0, 0, 1, offset.X, offset.Y );

    public static Affine2 Scale( float x, float y ) => new( x, 0, 0, y, 0, 0 );

    public static Affine2 Rotation( float radians, Point2 center )
    {
        Coordinate.Finite( radians, nameof( radians ) );
        var (sin, cos) = MathF.SinCos( radians );

        return Translation( new Vector2( -center.X, -center.Y ) )
            .Then( new Affine2( cos, sin, -sin, cos, 0, 0 ) )
            .Then( Translation( new Vector2( center.X, center.Y ) ) );
    }

    public Point2 Transform( Point2 point ) => new( ( float ) (( double ) M11 * point.X + ( double ) M21 * point.Y + Dx),
        ( float ) (( double ) M12 * point.X + ( double ) M22 * point.Y + Dy) );

    public Rect2 Transform( Rect2 rect )
    {
        var a = Transform( new Point2( rect.Left, rect.Top ) );
        var b = Transform( new Point2( rect.Right, rect.Top ) );
        var c = Transform( new Point2( rect.Right, rect.Bottom ) );
        var d = Transform( new Point2( rect.Left, rect.Bottom ) );

        return Rect2
            .FromPoints( a, b )
            .Union( Rect2.FromPoints( c, d ) );
    }

    public Affine2 Then( Affine2 next ) => new( ( float ) (( double ) M11 * next.M11 + ( double ) M12 * next.M21),
        ( float ) (( double ) M11 * next.M12 + ( double ) M12 * next.M22), ( float ) (( double ) M21 * next.M11 + ( double ) M22 * next.M21),
        ( float ) (( double ) M21 * next.M12 + ( double ) M22 * next.M22), ( float ) (( double ) Dx * next.M11 + ( double ) Dy * next.M21 + next.Dx),
        ( float ) (( double ) Dx * next.M12 + ( double ) Dy * next.M22 + next.Dy) );

    public bool TryInverse( out Affine2 inverse )
    {
        var determinant = ( double ) M11 * M22 - ( double ) M12 * M21;
        inverse = default;
        if ( determinant == 0 )
        {
            return false;
        }

        var a = ( float ) (M22 / determinant);
        var b = ( float ) (-M12 / determinant);
        var c = ( float ) (-M21 / determinant);
        var d = ( float ) (M11 / determinant);
        var x = ( float ) ((( double ) M21 * Dy - ( double ) M22 * Dx) / determinant);
        var y = ( float ) ((( double ) M12 * Dx - ( double ) M11 * Dy) / determinant);
        if ( !float.IsFinite( a ) || !float.IsFinite( b ) || !float.IsFinite( c ) || !float.IsFinite( d ) || !float.IsFinite( x ) || !float.IsFinite( y ) )
        {
            return false;
        }

        inverse = new Affine2( a, b, c, d, x, y );

        return true;
    }
}
