namespace Wayscriber.Domain.Kinds;

/// <summary>Stroke reach calculations shared by selection outlines and rendering bounds.</summary>
public static class ShapeStrokeBounds
{
    /// <summary>How far a stroke this wide along a shape's path reaches from it, with the shape's caps and joins.</summary>
    public static float StrokeReach( Shape shape, float width )
    {
        if ( shape.Style.Join == LineJoin.Miter && shape is StrokeShape or PolygonShape or ArrowShape )
        {
            return width * 4;
        }

        return width * (shape.Style.Cap == LineCap.Square || shape is RectangleShape && shape.Style.Join == LineJoin.Miter ? 0.7072f : 0.5f);
    }

    /// <summary>How far a shape's stroke reaches past its local bounds, or zero for shapes that do not stroke with <c>Style.Width</c>.</summary>
    public static float InkPadding( Shape shape ) => shape switch
    {
        TextShape or ImageShape or RedactionShape => 0,
        CalloutShape callout => StrokeReach( callout, MathF.Min( callout.Style.Width, callout.Radius / 3 ) ),
        StampShape stamp => StrokeReach( stamp, MathF.Min( stamp.Style.Width, stamp.Size * StampLimits.MaximumStrokeShare ) ),
        _ => StrokeReach( shape, shape.Style.Width )
    };
}
