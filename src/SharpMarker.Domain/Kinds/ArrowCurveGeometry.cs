namespace SharpMarker.Domain.Kinds;

public static class ArrowCurveGeometry
{
    public static Point2 Control( ArrowShape arrow ) => arrow.Start +
                                                        (arrow.End - arrow.Start) * 0.5f +
                                                        new Vector2( -(arrow.End.Y - arrow.Start.Y), arrow.End.X - arrow.Start.X ) * arrow.Bend;

    public static Point2 Point( ArrowShape arrow, float fraction )
    {
        var control = Control( arrow );
        var first = arrow.Start + (control - arrow.Start) * fraction;
        var second = control + (arrow.End - control) * fraction;

        return first + (second - first) * fraction;
    }

    public static Rect2 Bounds( ArrowShape arrow )
    {
        var bounds = Rect2.FromPoints( arrow.Start, arrow.End );
        if ( arrow.ArrowStyle != ArrowStyle.Curved )
        {
            return bounds;
        }

        var control = Control( arrow );
        var tx = Extremum( arrow.Start.X, control.X, arrow.End.X );
        var ty = Extremum( arrow.Start.Y, control.Y, arrow.End.Y );
        if ( tx is > 0 and < 1 )
        {
            var point = Point( arrow, tx );
            bounds = bounds.Union( Rect2.FromPoints( point, point ) );
        }

        if ( ty is > 0 and < 1 )
        {
            var point = Point( arrow, ty );
            bounds = bounds.Union( Rect2.FromPoints( point, point ) );
        }

        return bounds;
    }

    private static float Extremum( float start, float control, float end )
    {
        var divisor = start - 2 * control + end;

        return MathF.Abs( divisor ) < 0.0001f ? -1 : (start - control) / divisor;
    }

    /// <summary>The number's style: it grows with the stroke so a badge beside a thick arrow stays in proportion.</summary>
    public static TextStyle LabelStyle( ArrowShape arrow ) => new( FontNames.Sans, LabelFontSize( arrow ), 700 );

    /// <summary>The size of the number's style, without making the style.</summary>
    public static float LabelFontSize( ArrowShape arrow ) => MathF.Max( arrow.LabelSize, 10 + 0.8f * arrow.Style.Width );

    /// <summary>The number's badge: a circle around its digits beside the middle of the shaft, clear of the stroke.</summary>
    public static (Point2 Center, float Radius) Badge( ArrowShape arrow, Size2 digits )
    {
        var radius = MathF.Max( digits.Width, digits.Height ) / 2 +
                     0.3f *
                     LabelFontSize( arrow );

        var delta = arrow.End - arrow.Start;
        var center = arrow.ArrowStyle == ArrowStyle.Curved ? Point( arrow, 0.5f ) : arrow.Start + delta * 0.5f;
        var sign = arrow is { ArrowStyle: ArrowStyle.Curved, Bend: > 0 } ? 1 : -1;
        var offset = radius + 0.5f * arrow.Style.Width + 2;

        return (center + new Vector2( -delta.Y, delta.X ) * (sign * offset / MathF.Max( 0.0001f, delta.Length )), radius);
    }

    public static Rect2 LabelBox( ArrowShape arrow, Size2 size )
    {
        var (center, radius) = Badge( arrow, size );

        return new( center.X - radius, center.Y - radius, center.X + radius, center.Y + radius );
    }

    public static float BendThrough( Point2 start, Point2 end, Point2 control )
    {
        var delta = end - start;
        var middle = start + delta * 0.5f;
        var offset = control - middle;
        var squared = ( double ) delta.X * delta.X + ( double ) delta.Y * delta.Y;

        return squared < 0.0001 ? 0 : ( float ) Math.Clamp( (offset.Y * ( double ) delta.X - offset.X * ( double ) delta.Y) / squared, -1, 1 );
    }
}
