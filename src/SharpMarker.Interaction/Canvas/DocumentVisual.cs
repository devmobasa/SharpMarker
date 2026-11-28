using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using DrawingHandleNames = SharpMarker.Interaction.Names.DrawingHandleNames;

namespace SharpMarker.Interaction.Canvas;

/// <summary>Retained document nodes plus immutable gesture data. Painting applies previews without rebuilding the document.</summary>
public sealed record DocumentVisual( ImmutableArray<DisplayNode> Nodes, ShapePreviewVisual? Preview )
{
    /// <summary>Last-in-order filter draft; the retained prefix is borrowed, never copied on motion.</summary>
    public RedactionShape? Draft { get; init; }
}

public abstract record ShapePreviewVisual
{
    /// <summary>Attached arrows as they will land when the shapes the preview moves land.</summary>
    public ImmutableDictionary<ShapeId, Shape> Followers { get; init; } = ImmutableDictionary<ShapeId, Shape>.Empty;
}

public sealed record MoveVisual( IReadOnlySet<ShapeId> Targets, Vector2 Offset, Rect2? SelectionBounds ) : ShapePreviewVisual;

/// <summary>Bounds use ShapeLocal for a single shape, SelectionAxes for an aligned group, and SceneWorld for mixed groups/kind handles.</summary>
public enum ResizeSpace
{
    ShapeLocal, SceneWorld, SelectionAxes
}

public enum ResizeMode
{
    SingleShape, Group, KindHandle
}

public sealed record ResizeShapeAnchor(
    Rect2 LocalBounds,
    Affine2 LocalToWorld,
    Point2 WorldCenter,
    float? FontSize,
    ResizeAnchor FixedAnchor,
    Point2 FixedLocalPoint );

/// <summary>Frozen shape anchors plus frame-local scalars. Target count does not determine the resize mode.</summary>
public sealed record ResizeVisual(
    IReadOnlySet<ShapeId> Targets,
    ResizeMode Mode,
    ResizeSpace Space,
    IReadOnlyDictionary<ShapeId, ResizeShapeAnchor> Anchors,
    Rect2 OriginalBounds,
    Rect2 TargetBounds,
    float ScaleX,
    float ScaleY,
    HandleId Handle,
    Point2 PointerWorld,
    Modifiers Modifiers ) : ShapePreviewVisual
{
    public Affine2 FrameToWorld { get; init; } = Affine2.Identity;

    public float FrameAngle { get; init; }

    public Shape Resolve( Shape shape, ShapeKindRegistry kinds, ShapeContext context )
    {
        if ( !Targets.Contains( shape.Id ) )
        {
            return shape;
        }

        var geometry = Anchors[shape.Id];
        var kind = kinds.For( shape );
        if ( Mode == ResizeMode.KindHandle )
        {
            geometry.LocalToWorld.TryInverse( out var inverse );

            return kind.MoveHandle( shape, Handle, inverse.Transform( PointerWorld ), new( Modifiers.HasFlag( Modifiers.Shift ) ), context );
        }

        if ( Mode == ResizeMode.SingleShape && geometry.FontSize is { } font )
        {
            return ResizeText( shape, kind, geometry, font, context );
        }

        if ( Mode == ResizeMode.SingleShape )
        {
            return kind.Resize( shape, geometry.LocalBounds, TargetBounds, new( geometry.FixedAnchor ), context );
        }

        var local = geometry.LocalBounds;
        var swapped = MathF.Abs( MathF.Sin( shape.Placement.Rotation - FrameAngle ) ) > 0.5f;
        var x = swapped ? ScaleY : ScaleX;
        var y = swapped ? ScaleX : ScaleY;
        var resized = kind.Resize( shape, local, new( local.Left, local.Top, local.Left + local.Width * x, local.Top + local.Height * y ),
            new( geometry.FixedAnchor ), context );

        FrameToWorld.TryInverse( out var inverseFrame );
        var center = inverseFrame.Transform( geometry.WorldCenter );
        var nextCenter = FrameToWorld.Transform( new Point2( TargetBounds.Left + (center.X - OriginalBounds.Left) * ScaleX,
            TargetBounds.Top + (center.Y - OriginalBounds.Top) * ScaleY ) );

        var actual = kinds.WorldBounds( resized, context ).Center;

        return resized with { Placement = resized.Placement with { Origin = resized.Placement.Origin + (nextCenter - actual) } };
    }

    /// <summary>
    /// A side grip sets how wide the text wraps, keeping its size and the top of the opposite edge where they were, as the text
    /// editor's wrap grip does. Any other grip scales the font and the wrap width together, so the lines break in the same places.
    /// </summary>
    private Shape ResizeText( Shape shape, IShapeKind kind, ResizeShapeAnchor geometry, float font, ShapeContext context )
    {
        var before = TextKind.Content( shape );
        TextShape after;
        var anchor = geometry.FixedAnchor;
        if ( Handle.Value is DrawingHandleNames.E or DrawingHandleNames.W )
        {
            var minimum = MathF.Max( 40, before.TextStyle.Size * 2 );
            after = before with { WrapWidth = MathF.Max( minimum, TextBackdrop.WrapForWidth( before.TextStyle, TargetBounds.Width ) ) };
            anchor = Handle.Value == DrawingHandleNames.E ? ResizeAnchor.TopLeft : ResizeAnchor.TopRight;
        }
        else
        {
            var size = Math.Clamp( font * ScaleY, 8, 200 );
            after = before with { TextStyle = before.TextStyle with { Size = size }, WrapWidth = before.WrapWidth * (size / font) };
        }

        var bounds = kind.LocalBounds( after, context );

        return ShapeTransforms.ApplyLocalChange( shape, after, geometry.LocalBounds, bounds, AnchorPoint( geometry.LocalBounds, anchor ),
            AnchorPoint( bounds, anchor ) );
    }

    internal static Point2 AnchorPoint( Rect2 box, ResizeAnchor anchor ) => anchor switch
    {
        ResizeAnchor.BottomRight => new( box.Right, box.Bottom ),
        ResizeAnchor.BottomLeft => new( box.Left, box.Bottom ),
        ResizeAnchor.TopRight => new( box.Right, box.Top ),
        ResizeAnchor.TopLeft => new( box.Left, box.Top ),
        ResizeAnchor.Bottom => new( box.Center.X, box.Bottom ),
        ResizeAnchor.Top => new( box.Center.X, box.Top ),
        ResizeAnchor.Left => new( box.Left, box.Center.Y ),
        ResizeAnchor.Right => new( box.Right, box.Center.Y ),
        _ => box.Center
    };
}

public sealed record StyleVisual( IReadOnlySet<ShapeId> Targets, PropertyId Property, PropertyValue Value ) : ShapePreviewVisual;

public sealed record EraseVisual( ImmutableStack<ShapeId> Targets ) : ShapePreviewVisual;

/// <summary>
/// Pixel-eraser instruction shared by painting and commit: each listed stroke is replaced at its own z-position by its remaining
/// pieces (none when fully erased). Unlisted shapes, including every non-ink kind, are untouched.
/// </summary>
public sealed record StrokeEraseVisual( ImmutableDictionary<ShapeId, ImmutableArray<Shape>> Pieces ) : ShapePreviewVisual
{
    public static StrokeEraseVisual Empty { get; } = new( ImmutableDictionary<ShapeId, ImmutableArray<Shape>>.Empty );

    public EditResult<Scene> Apply( Scene scene ) => SceneEdits.Split( scene, Pieces );

    /// <summary>The one-to-one view used by selection handles: the piece that keeps the stroke's id, or null once it is gone.</summary>
    public Shape? Resolve( Shape shape )
    {
        if ( !Pieces.TryGetValue( shape.Id, out var pieces ) )
        {
            return shape;
        }

        return !pieces.IsEmpty && pieces[0].Id == shape.Id ? pieces[0] : null;
    }
}

public sealed record ReplaceVisual( Shape Shape ) : ShapePreviewVisual;

public sealed record RotateVisual(
    IReadOnlySet<ShapeId> Targets,
    IReadOnlyDictionary<ShapeId, Rect2> Bounds,
    IReadOnlySet<ShapeId> Turning,
    Point2 Pivot,
    float Radians ) : ShapePreviewVisual
{
    public Rect2? SelectionBounds { get; init; }

    public Shape Resolve( Shape shape ) => Targets.Contains( shape.Id )
        ? ShapeTransforms.RotateAbout( shape, Bounds[shape.Id], Pivot, Radians, Turning.Contains( shape.Id ) )
        : shape;
}
