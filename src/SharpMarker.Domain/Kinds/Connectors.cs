using System.Collections.Immutable;

namespace SharpMarker.Domain;

public enum ArrowEnd
{
    Start, End
}

/// <summary>
/// Arrows attached to shapes. An attached end sits where the line towards the other end crosses its target's outline, plus a small gap, and every edit
/// settles attached arrows here, in the same undo step. An arrow still draws as an arrow: only its end points change, and a page with no attachments pays
/// one scan per edit.
/// </summary>
public static class Connectors
{
    /// <summary>The gap an end keeps from its target, beyond half the line's width.</summary>
    private const float Clearance = 4;

    private const float Degenerate = 0.001f;

    public static bool IsTarget( Shape shape ) =>
        shape is RectangleShape or EllipseShape or PolygonShape or TextShape or CalloutShape or StampShape or ImageShape;

    public static bool IsArrow( Shape shape ) => shape is ArrowShape;

    public static bool HasAttachment( Shape shape ) => shape is ArrowShape { StartAttachment: not null } or ArrowShape { EndAttachment: not null };

    /// <summary>The fixed end's attachment while the other end is dragged; non-arrows have no attachment.</summary>
    public static ShapeId? OtherAttachment( Shape shape, ArrowEnd draggedEnd )
    {
        if ( shape is not ArrowShape arrow )
        {
            return null;
        }

        return draggedEnd == ArrowEnd.Start ? arrow.EndAttachment : arrow.StartAttachment;
    }

    /// <summary>The shape with its ends attached to these targets; a shape that is no arrow stays as it is.</summary>
    public static Shape Attached( Shape shape, ShapeId? start, ShapeId? end )
    {
        if ( shape is not ArrowShape arrow )
        {
            return shape;
        }

        return arrow with { StartAttachment = start, EndAttachment = end == start ? null : end };
    }

    /// <summary>An explicit endpoint drop, settled on its picked target before automatic reconciliation checks ordinary movement.</summary>
    public static Scene Retargeted( Scene scene, ShapeId id, ArrowEnd end, ShapeId? target, ShapeKindRegistry kinds, ShapeContext context )
    {
        var index = SceneIndex.For( scene );
        if ( !index.TryGet( id, out var shape ) || shape is not ArrowShape { Locked: false } arrow )
        {
            return scene;
        }

        var attached = end == ArrowEnd.Start ? arrow with { StartAttachment = target } : arrow with { EndAttachment = target };

        var startTarget = Target( attached.StartAttachment, index );
        var endTarget = Target( attached.EndAttachment, index );

        var settled = Settled( attached, startTarget, endTarget, kinds, context );

        var shapes = scene.Shapes.Select( item => item.Id == id ? settled : item );

        return scene with { Shapes = [.. shapes] };
    }

    /// <summary>Copies keep attachments to what was copied with them, and drop the others.</summary>
    public static Shape Remapped( Shape copy, IReadOnlyDictionary<ShapeId, ShapeId> copies )
    {
        if ( copy is not ArrowShape arrow )
        {
            return copy;
        }

        return arrow with { StartAttachment = Mapped( arrow.StartAttachment, copies ), EndAttachment = Mapped( arrow.EndAttachment, copies ) };
    }

    private static ShapeId? Mapped( ShapeId? id, IReadOnlyDictionary<ShapeId, ShapeId> copies )
    {
        return id is { } source && copies.TryGetValue( source, out var mapped ) ? mapped : null;
    }

    /// <summary>
    /// The scene after an edit, with attached arrows following their targets. An end whose target is gone stays where it is, detached. An end moved away
    /// from a target that stayed where it was has left it. A locked arrow does not follow. An arrow that is settled already keeps its instance, and so
    /// does a scene where every arrow is: caches and undo steps hold on to them.
    /// </summary>
    public static Scene Reconcile( Scene before, Scene after, ShapeKindRegistry kinds, ShapeContext context )
    {
        var involved = AttachedArrowsAndTargets( after );
        if ( involved.Count == 0 )
        {
            return after;
        }

        var shapes = ShapesNamed( after, involved );
        var previous = ShapesNamed( before, involved );
        ImmutableArray<Shape>.Builder? settled = null;
        for ( var index = 0; index < after.Shapes.Length; index++ )
        {
            if ( after.Shapes[index] is not ArrowShape arrow || !HasAttachment( arrow ) )
            {
                continue;
            }

            var reconciled = Reconciled( arrow, shapes, previous, kinds, context );
            if ( reconciled != arrow )
            {
                settled ??= after.Shapes.ToBuilder( );
                settled[index] = reconciled;
            }
        }

        return settled is null ? after : after with { Shapes = settled.DrainToImmutable( ) };
    }

    private static HashSet<ShapeId> AttachedArrowsAndTargets( Scene scene )
    {
        var ids = new HashSet<ShapeId>( );
        foreach ( var shape in scene.Shapes )
        {
            if ( shape is not ArrowShape arrow || !HasAttachment( arrow ) )
            {
                continue;
            }

            ids.Add( arrow.Id );
            if ( arrow.StartAttachment is { } start )
            {
                ids.Add( start );
            }

            if ( arrow.EndAttachment is { } end )
            {
                ids.Add( end );
            }
        }

        return ids;
    }

    private static Dictionary<ShapeId, Shape> ShapesNamed( Scene scene, HashSet<ShapeId> ids )
    {
        var named = new Dictionary<ShapeId, Shape>( ids.Count );
        foreach ( var shape in scene.Shapes )
        {
            if ( ids.Contains( shape.Id ) )
            {
                named.Add( shape.Id, shape );
            }
        }

        return named;
    }

    private static ArrowShape Reconciled( ArrowShape arrow, Dictionary<ShapeId, Shape> shapes, Dictionary<ShapeId, Shape> previous, ShapeKindRegistry kinds,
        ShapeContext context )
    {
        var was = previous.GetValueOrDefault( arrow.Id ) as ArrowShape;
        var startTarget = Kept( arrow, was, ArrowEnd.Start, shapes, previous, kinds, context );
        var endTarget = Kept( arrow, was, ArrowEnd.End, shapes, previous, kinds, context );
        var kept = arrow with { StartAttachment = startTarget?.Id, EndAttachment = endTarget?.Id };
        if ( arrow.Locked )
        {
            return kept;
        }

        return Settled( kept, startTarget, endTarget, kinds, context );
    }

    private static Shape? Kept( ArrowShape arrow, ArrowShape? was, ArrowEnd end, Dictionary<ShapeId, Shape> shapes, Dictionary<ShapeId, Shape> previous,
        ShapeKindRegistry kinds, ShapeContext context )
    {
        if ( Attachment( arrow, end ) is not { } target || !shapes.TryGetValue( target, out var shape ) || !IsTarget( shape ) )
        {
            return null;
        }

        if ( was is null || Attachment( was, end ) != target || !previous.TryGetValue( target, out var before ) )
        {
            return shape;
        }

        var stayed = kinds.WorldBounds( before, context ) == kinds.WorldBounds( shape, context );
        if ( stayed && HasLeft( shape, arrow, was, end, kinds, context ) )
        {
            return null;
        }

        return shape;
    }

    /// <summary>
    /// Whether the arrow's end went away from a target that stayed where it was. An end that did not move has not left, however far a thinner line
    /// would end from the target now. A locked arrow does not follow, so a target that moved on earlier has left its end behind.
    /// </summary>
    private static bool HasLeft( Shape target, ArrowShape arrow, ArrowShape was, ArrowEnd end, ShapeKindRegistry kinds, ShapeContext context )
    {
        var point = WorldEnd( arrow, end, kinds, context );
        if ( !was.Locked && point == WorldEnd( was, end, kinds, context ) )
        {
            return false;
        }

        return !IsBeside( target, point, arrow, kinds, context );
    }

    private static ShapeId? Attachment( ArrowShape arrow, ArrowEnd end ) => end == ArrowEnd.Start ? arrow.StartAttachment : arrow.EndAttachment;

    private static bool IsBeside( Shape target, Point2 end, ArrowShape arrow, ShapeKindRegistry kinds, ShapeContext context ) => kinds
        .WorldBounds( target, context )
        .Inflate( Gap( arrow ) + Clearance )
        .Contains( end );

    /// <summary>
    /// Where the arrows will land while a gesture resolves the shapes they are attached to: for the preview, on every frame. Their targets were
    /// looked up when the gesture began, so a frame costs nothing for each shape of the scene.
    /// </summary>
    public static ImmutableDictionary<ShapeId, Shape> Following( ImmutableArray<AttachedArrow> arrows, Func<Shape, Shape?> resolve, ShapeKindRegistry kinds,
        ShapeContext context )
    {
        if ( arrows.IsEmpty )
        {
            return ImmutableDictionary<ShapeId, Shape>.Empty;
        }

        var following = ImmutableDictionary.CreateBuilder<ShapeId, Shape>( );
        foreach ( var attached in arrows )
        {
            var start = attached.Start is { } startTarget ? resolve( startTarget ) : null;
            var end = attached.End is { } endTarget ? resolve( endTarget ) : null;
            following[attached.Arrow.Id] = Settled( attached.Arrow, start, end, kinds, context );
        }

        return following.ToImmutable( );
    }

    /// <summary>
    /// The unlocked arrows attached to one of <paramref name="targets"/> that are not themselves among <paramref name="moving"/>, each with the
    /// shapes its ends are attached to in the scene, looked up once as a gesture begins.
    /// </summary>
    public static ImmutableArray<AttachedArrow> ArrowsOn( Scene scene, IReadOnlySet<ShapeId> targets, IReadOnlySet<ShapeId> moving )
    {
        var arrows = scene
            .Shapes.Where( shape => IsFollower( shape, targets, moving ) )
            .Cast<ArrowShape>( )
            .ToArray( );

        if ( arrows.Length == 0 )
        {
            return [];
        }

        var index = SceneIndex.For( scene );

        return [.. arrows.Select( arrow => new AttachedArrow( arrow, Target( arrow.StartAttachment, index ), Target( arrow.EndAttachment, index ) ) )];
    }

    private static Shape? Target( ShapeId? id, SceneIndex index )
    {
        return id is { } target && index.TryGet( target, out var shape ) ? shape : null;
    }

    private static bool IsFollower( Shape shape, IReadOnlySet<ShapeId> targets, IReadOnlySet<ShapeId> moving )
    {
        if ( shape is not ArrowShape { Locked: false } arrow || moving.Contains( arrow.Id ) )
        {
            return false;
        }

        return arrow.StartAttachment is { } start && targets.Contains( start ) || arrow.EndAttachment is { } end && targets.Contains( end );
    }

    /// <summary>
    /// The topmost target containing the point, otherwise the nearest target accepted by its selection hit test with the scene tolerance.
    /// Equal distances prefer the topmost target. The excluded target is never picked.
    /// </summary>
    public static Shape? TargetAt( Scene scene, Point2 point, ShapeId? except, ShapeKindRegistry kinds, ShapeContext context, float tolerance )
    {
        Shape? nearest = null;
        var nearestDistance = float.PositiveInfinity;
        for ( var index = scene.Shapes.Length - 1; index >= 0; index-- )
        {
            var shape = scene.Shapes[index];
            if ( shape.Id == except || !IsTarget( shape ) || !IsWithinPickBounds( shape, point, tolerance, kinds, context ) )
            {
                continue;
            }

            var distance = DistanceToBounds( shape, point, kinds, context );
            if ( distance == 0 )
            {
                return shape;
            }

            if ( distance < nearestDistance && kinds.WorldHitTest( shape, point, tolerance, context ) )
            {
                nearest = shape;
                nearestDistance = distance;
            }
        }

        return nearest;
    }

    private static bool IsWithinPickBounds( Shape shape, Point2 point, float tolerance, ShapeKindRegistry kinds, ShapeContext context )
    {
        var local = kinds
            .For( shape )
            .LocalBounds( shape, context );

        // Every target kind accepts at most this local expansion. The exact hit test may accept less.
        var expanded = local.Inflate( tolerance + shape.Style.Width / 2 );
        var toWorld = shape.Placement.Transform( local );
        var world = toWorld.Transform( expanded );

        return world.Contains( point );
    }

    private static float DistanceToBounds( Shape shape, Point2 point, ShapeKindRegistry kinds, ShapeContext context )
    {
        var local = kinds
            .For( shape )
            .LocalBounds( shape, context );

        var toWorld = shape.Placement.Transform( local );
        if ( !toWorld.TryInverse( out var toLocal ) )
        {
            return float.PositiveInfinity;
        }

        var position = toLocal.Transform( point );
        var nearest = new Point2( Math.Clamp( position.X, local.Left, local.Right ), Math.Clamp( position.Y, local.Top, local.Bottom ) );

        return (position - nearest).Length;
    }

    private static ArrowShape Settled( ArrowShape arrow, Shape? startTarget, Shape? endTarget, ShapeKindRegistry kinds, ShapeContext context )
    {
        if ( startTarget is null && endTarget is null )
        {
            return arrow;
        }

        var (start, end) = WorldEnds( arrow, kinds, context );
        var fromStart = startTarget is null ? start : WorldCentre( startTarget, kinds, context );
        var fromEnd = endTarget is null ? end : WorldCentre( endTarget, kinds, context );
        var gap = Gap( arrow );
        var settledStart = startTarget is null ? start : Edge( startTarget, fromEnd, gap, kinds, context );
        var settledEnd = endTarget is null ? end : Edge( endTarget, fromStart, gap, kinds, context );
        var origin = arrow.Placement.Origin;

        return arrow with
        {
            Placement = new( origin, 0 ),
            Start = Relative( settledStart, origin ),
            End = Relative( settledEnd, origin )
        };
    }

    private static Point2 Relative( Point2 point, Point2 origin )
    {
        var offset = point - origin;

        return new( offset.X, offset.Y );
    }

    private static float Gap( ArrowShape arrow ) => arrow.Style.Width / 2 + Clearance;

    private static (Point2 Start, Point2 End) WorldEnds( ArrowShape arrow, ShapeKindRegistry kinds, ShapeContext context )
    {
        var toWorld = arrow.Placement.Transform( kinds.For( arrow ).LocalBounds( arrow, context ) );

        return (toWorld.Transform( arrow.Start ), toWorld.Transform( arrow.End ));
    }

    private static Point2 WorldEnd( ArrowShape arrow, ArrowEnd end, ShapeKindRegistry kinds, ShapeContext context )
    {
        var ends = WorldEnds( arrow, kinds, context );

        return end == ArrowEnd.Start ? ends.Start : ends.End;
    }

    private static Point2 WorldCentre( Shape shape, ShapeKindRegistry kinds, ShapeContext context ) => kinds
        .WorldBounds( shape, context ).Center;

    /// <summary>Where the line from the target's centre towards <paramref name="from"/> leaves its outline, plus <paramref name="gap"/>.</summary>
    private static Point2 Edge( Shape target, Point2 from, float gap, ShapeKindRegistry kinds, ShapeContext context )
    {
        var local = kinds
            .For( target )
            .LocalBounds( target, context );

        var toWorld = target.Placement.Transform( local );
        if ( !toWorld.TryInverse( out var toLocal ) )
        {
            return WorldCentre( target, kinds, context );
        }

        var aim = toLocal.Transform( from );
        var centre = local.Center;
        var x = aim.X - centre.X;
        var y = aim.Y - centre.Y;
        var length = MathF.Sqrt( x * x + y * y );
        if ( length < Degenerate )
        {
            return toWorld.Transform( centre );
        }

        var along = Reach( target, local, x, y ) + gap / length;

        return toWorld.Transform( new Point2( centre.X + x * along, centre.Y + y * along ) );
    }

    /// <summary>How many times (x, y) reaches from the centre to the outline: a true ellipse for round shapes, the box for the rest.</summary>
    private static float Reach( Shape target, Rect2 local, float x, float y )
    {
        var width = MathF.Max( local.Width / 2, Degenerate );
        var height = MathF.Max( local.Height / 2, Degenerate );
        if ( target is EllipseShape or CalloutShape )
        {
            return 1 / MathF.Sqrt( x * x / (width * width) + y * y / (height * height) );
        }

        var across = MathF.Abs( x ) < Degenerate ? float.MaxValue : width / MathF.Abs( x );
        var down = MathF.Abs( y ) < Degenerate ? float.MaxValue : height / MathF.Abs( y );

        return MathF.Min( across, down );
    }
}

/// <summary>An arrow attached to a shape a gesture works on, with the shapes its ends were attached to when the gesture began.</summary>
public sealed record AttachedArrow( ArrowShape Arrow, Shape? Start, Shape? End );
