namespace SharpMarker.Domain;

/// <summary>Changes local geometry without moving its coordinate origin in world space (F2).</summary>
public static class ShapeTransforms
{
    public static Shape ApplyLocalChange( Shape before, Shape after, Rect2 oldBounds, Rect2 newBounds, Point2 oldFixedPoint = default,
        Point2 newFixedPoint = default )
    {
        var fixedWorld = before
            .Placement.Transform( oldBounds )
            .Transform( oldFixedPoint );

        return PlaceAnchor( after, newBounds, newFixedPoint, fixedWorld );
    }

    public static float NormalizeAngle( float radians ) => MathF.IEEERemainder( radians, 2 * MathF.PI );

    public static Shape RotateAbout( Shape shape, Rect2 bounds, Point2 pivot, float radians, bool turns )
    {
        var center = shape
            .Placement.Transform( bounds )
            .Transform( bounds.Center );

        var moved = Affine2
            .Rotation( radians, pivot )
            .Transform( center );

        var angle = turns ? NormalizeAngle( shape.Placement.Rotation + radians ) : shape.Placement.Rotation;

        return shape with { Placement = new( new( moved.X - bounds.Center.X, moved.Y - bounds.Center.Y ), angle ) };
    }

    internal static Shape PlaceAnchor( Shape shape, Rect2 bounds, Point2 local, Point2 world )
    {
        var rotated = Affine2
            .Rotation( shape.Placement.Rotation, bounds.Center )
            .Transform( local );

        return shape with { Placement = shape.Placement with { Origin = new( world.X - rotated.X, world.Y - rotated.Y ) } };
    }

    internal static Point2 Anchor( Rect2 box, ResizeAnchor anchor ) => anchor switch
    {
        ResizeAnchor.TopLeft => new( box.Left, box.Top ),
        ResizeAnchor.TopRight => new( box.Right, box.Top ),
        ResizeAnchor.BottomRight => new( box.Right, box.Bottom ),
        ResizeAnchor.BottomLeft => new( box.Left, box.Bottom ),
        ResizeAnchor.Top => new( box.Center.X, box.Top ),
        ResizeAnchor.Right => new( box.Right, box.Center.Y ),
        ResizeAnchor.Bottom => new( box.Center.X, box.Bottom ),
        ResizeAnchor.Left => new( box.Left, box.Center.Y ),
        _ => box.Center
    };

    internal static Rect2 AtAnchor( Point2 point, float width, float height, ResizeAnchor anchor )
    {
        var unit = Anchor( new( 0, 0, 1, 1 ), anchor );
        var left = point.X - unit.X * width;
        var top = point.Y - unit.Y * height;

        return new( left, top, left + width, top + height );
    }
}
