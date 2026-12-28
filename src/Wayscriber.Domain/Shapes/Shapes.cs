using System.Collections.Immutable;

namespace Wayscriber.Domain;

public readonly record struct Placement( Point2 Origin, float Rotation )
{
    public Affine2 Transform( Rect2 localBounds ) => Affine2
        .Rotation( Rotation, localBounds.Center )
        .Then( Affine2.Translation( new Vector2( Origin.X, Origin.Y ) ) );
}

public abstract record Shape
{
    public required ShapeId Id { get; init; }

    public required Placement Placement { get; init; }

    public required Style Style { get; init; }

    public GroupId? Group { get; init; }

    public bool Locked { get; init; }
}

public enum StrokeKind
{
    Pen, Highlighter
}

public enum ArrowStyle
{
    Standard, Pointy, Curved
}

public enum ArrowHeads
{
    End, Start, Both
}

public enum PolygonGeneratorKind
{
    Triangle, Parallelogram, Rhombus, Regular, Freeform
}

public readonly record struct PolygonGenerator( PolygonGeneratorKind Kind, int Sides = 3, float Skew = 0 );

public enum RedactionMode
{
    Blur, Pixelate, Secure, BlackOut
}

public enum RedactionAreaKind
{
    Rectangle, Ellipse
}

public readonly record struct RedactionArea( RedactionAreaKind Kind, Size2 Size );

public sealed record StrokeShape : Shape
{
    public required ImmutableArray<Point2> Points { get; init; }

    /// <summary>One normalized width multiplier per point, not raw device pressure; null means the style's full width.</summary>
    public ImmutableArray<float>? Pressure { get; init; }

    public StrokeKind Kind { get; init; }
}

public sealed record LineShape : Shape
{
    public Point2 Start { get; init; }

    public Point2 End { get; init; }
}

public sealed record ArrowShape : Shape
{
    public Point2 Start { get; init; }

    public Point2 End { get; init; }

    public ArrowStyle ArrowStyle { get; init; }

    public ArrowHeads Heads { get; init; }

    public float Bend { get; init; }

    public float HeadLength { get; init; } = 32;

    public float HeadAngle { get; init; } = 28;

    public float LabelSize { get; init; } = ArrowDefaults.DefaultLabelSize;

    public int? Label { get; init; }

    /// <summary>The shape the arrow's start follows; see <see cref="Connectors"/>.</summary>
    public ShapeId? StartAttachment { get; init; }

    /// <summary>The shape the arrow's end follows.</summary>
    public ShapeId? EndAttachment { get; init; }
}

public sealed record RectangleShape : Shape
{
    public Size2 Size { get; init; }

    public float CornerRadius { get; init; }
}

public sealed record EllipseShape : Shape
{
    public Size2 Size { get; init; }
}

public sealed record PolygonShape : Shape
{
    public required ImmutableArray<Point2> Vertices { get; init; }

    public PolygonGenerator Generator { get; init; } = new( PolygonGeneratorKind.Triangle, 3 );
}

public static class CalloutLimits
{
    public const float DefaultRadius = 18;

    public const float MinimumRadius = 2;

    public const float MaximumRadius = 500;

    /// <summary>The badge ring's default width, thinner than the pen so it frames the filled circle cleanly.</summary>
    public const float DefaultWidth = 2;

    /// <summary>A callout's digits are drawn bold at this multiple of its radius.</summary>
    public const float LabelSizePerRadius = 1.1f;
}

public sealed record CalloutShape : Shape
{
    public int Number { get; init; }

    public float Radius { get; init; } = CalloutLimits.DefaultRadius;
}

public sealed record TextShape : Shape
{
    public required string Text { get; init; }

    public required TextStyle TextStyle { get; init; }

    public float? WrapWidth { get; init; }
}

public sealed record ImageShape : Shape
{
    public AssetId Asset { get; init; }

    public Size2 Size { get; init; }

    public Rect2? Crop { get; init; }
}

public sealed record RedactionShape : Shape
{
    public RedactionArea Area { get; init; }

    public RedactionMode Mode { get; init; } = RedactionMode.Secure;

    public float Strength { get; init; } = 12;
}
