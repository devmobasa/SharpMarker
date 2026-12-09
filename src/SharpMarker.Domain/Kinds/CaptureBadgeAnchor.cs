namespace SharpMarker.Domain.Kinds;

/// <summary>The attachment point of a path badge, and the path used to keep the plate clear of the ink.</summary>
public readonly record struct CaptureBadgeAnchor( Point2 Point, float Clearance, Shape Shape, IShapeKind Kind, Rect2? ArrowLabel, Affine2 ToLocal )
{
    private const float InkGapPixels = 1;

    public static CaptureBadgeAnchor? For( Shape shape, IShapeKind kind, ShapeContext context, Rect2 bounds, Affine2 toPixels )
    {
        if ( shape is not (ArrowShape or LineShape or StrokeShape { Points.IsDefaultOrEmpty: false }) ||
             !toPixels.TryInverse( out var toLocal ) )
        {
            return null;
        }

        var point = shape switch
        {
            ArrowShape arrow => toPixels.Transform( arrow.Start ),
            LineShape line => toPixels.Transform( line.Start ),
            StrokeShape stroke => ClosestPoint( stroke, toPixels, new( bounds.Left, bounds.Top ) ),
            _ => default
        };
        var scale = MathF.Max( new Vector2( toPixels.M11, toPixels.M21 ).Length, new Vector2( toPixels.M12, toPixels.M22 ).Length );

        Rect2? label = null;
        if ( shape is ArrowShape { Label: not null } numbered )
        {
            label = ArrowKind.LabelBox( numbered, context );
            shape = numbered with { Label = null };
        }

        return new( point, shape.Style.Width * scale / 2 + InkGapPixels, shape, kind, label, toLocal );
    }

    private static Point2 ClosestPoint( StrokeShape stroke, Affine2 toPixels, Point2 corner )
    {
        var points = stroke.Points.AsSpan( );
        var previous = toPixels.Transform( points[0] );
        var nearest = previous;
        var distance = (nearest - corner).Length;

        foreach ( var point in points[1..] )
        {
            var next = toPixels.Transform( point );
            var projected = Project( corner, previous, next );
            var candidateDistance = (projected - corner).Length;
            if ( candidateDistance < distance )
            {
                nearest = projected;
                distance = candidateDistance;
            }

            previous = next;
        }

        return nearest;
    }

    private static Point2 Project( Point2 point, Point2 start, Point2 end )
    {
        var segment = end - start;
        var offset = point - start;
        var lengthSquared = ( double ) segment.X * segment.X + ( double ) segment.Y * segment.Y;
        if ( lengthSquared == 0 )
        {
            return start;
        }

        var fraction = Math.Clamp( (offset.X * ( double ) segment.X + offset.Y * ( double ) segment.Y) / lengthSquared, 0, 1 );

        return start + segment * ( float ) fraction;
    }

    public bool Intersects( Rect2 badge )
    {
        var radius = badge.Height / 2;
        var scale = MathF.Max( new Vector2( ToLocal.M11, ToLocal.M21 ).Length, new Vector2( ToLocal.M12, ToLocal.M22 ).Length );
        var tolerance = radius * scale;
        var middle = badge.Center;

        return HitsInk( ToLocal.Transform( middle ), tolerance ) ||
               HitsInk( ToLocal.Transform( new Point2( badge.Left + radius, middle.Y ) ), tolerance ) ||
               HitsInk( ToLocal.Transform( new Point2( badge.Right - radius, middle.Y ) ), tolerance );
    }

    private bool HitsInk( Point2 point, float tolerance ) =>
        Kind.HitTest( Shape, point, tolerance, null! ) || ArrowLabel?.Inflate( tolerance ).Contains( point ) == true;
}
