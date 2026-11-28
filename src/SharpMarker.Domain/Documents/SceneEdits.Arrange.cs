using System.Collections.Immutable;

namespace SharpMarker.Domain;

public enum AlignEdge
{
    Left, Center, Right, Top, Middle, Bottom
}

/// <summary>Lining shapes up by their visual bounds. A group counts as one item, and a locked item stays where it is but still counts as a reference.</summary>
public static partial class SceneEdits
{
    public const int MinimumAlignItems = 2;

    public const int MinimumDistributeItems = 3;

    private readonly record struct ArrangeItem( ImmutableArray<ShapeId> Ids, Rect2 Bounds, bool Movable );

    /// <summary>How many items the shapes are, a group being one.</summary>
    public static int ArrangeItemCount( IEnumerable<Shape> shapes ) => shapes
        .Select( shape => shape.Group is { } group ? group.Value : shape.Id.Value )
        .Distinct( )
        .Count( );

    public static EditResult<Scene> Align( Scene scene, IEnumerable<ShapeId> ids, AlignEdge edge, ShapeKindRegistry kinds, ShapeContext context )
    {
        var items = ArrangeItems( scene, ids, kinds, context );
        if ( items.Length < MinimumAlignItems )
        {
            return new( scene, EditRefusal.NoSelection );
        }

        var box = items
            .Select( item => item.Bounds )
            .Aggregate( ( left, right ) => left.Union( right ) );

        return Offset( scene, items.Select( item => (item, AlignOffset( item.Bounds, box, edge )) ) );
    }

    public static EditResult<Scene> Distribute( Scene scene, IEnumerable<ShapeId> ids, bool horizontally, ShapeKindRegistry kinds, ShapeContext context )
    {
        var items = ArrangeItems( scene, ids, kinds, context );
        if ( items.Length < MinimumDistributeItems )
        {
            return new( scene, EditRefusal.NoSelection );
        }

        return Offset( scene, DistributeOffsets( items, horizontally ) );
    }

    private static Vector2 AlignOffset( Rect2 item, Rect2 box, AlignEdge edge ) => edge switch
    {
        AlignEdge.Left => new( box.Left - item.Left, 0 ),
        AlignEdge.Center => new( box.Center.X - item.Center.X, 0 ),
        AlignEdge.Right => new( box.Right - item.Right, 0 ),
        AlignEdge.Top => new( 0, box.Top - item.Top ),
        AlignEdge.Middle => new( 0, box.Center.Y - item.Center.Y ),
        _ => new( 0, box.Bottom - item.Bottom )
    };

    /// <summary>The first and last in reading order stay; the others move so the gaps between all of them are equal.</summary>
    private static IEnumerable<(ArrangeItem Item, Vector2 Offset)> DistributeOffsets( ImmutableArray<ArrangeItem> items, bool horizontally )
    {
        var ordered = items
            .OrderBy( item => horizontally ? item.Bounds.Left : item.Bounds.Top )
            .ToArray( );

        var total = ordered.Sum( item => horizontally ? item.Bounds.Width : item.Bounds.Height );
        var first = horizontally ? ordered[0].Bounds.Left : ordered[0].Bounds.Top;
        var last = horizontally ? ordered[^1].Bounds.Right : ordered[^1].Bounds.Bottom;
        var gap = (last - first - total) / (ordered.Length - 1);
        var next = first;
        foreach ( var item in ordered )
        {
            var start = horizontally ? item.Bounds.Left : item.Bounds.Top;
            var size = horizontally ? item.Bounds.Width : item.Bounds.Height;
            var moved = next - start;
            yield return (item, horizontally ? new( moved, 0 ) : new( 0, moved ));

            next += size + gap;
        }
    }

    private static EditResult<Scene> Offset( Scene scene, IEnumerable<(ArrangeItem Item, Vector2 Offset)> moves )
    {
        var offsets = new Dictionary<ShapeId, Vector2>( );
        foreach ( var (item, offset) in moves )
        {
            if ( !item.Movable || offset.Length < ArrangeTolerance )
            {
                continue;
            }

            foreach ( var id in item.Ids )
            {
                offsets[id] = offset;
            }
        }

        if ( offsets.Count == 0 )
        {
            return new( scene, EditRefusal.NoChange );
        }

        return Transform( scene, offsets.Keys, shape =>
        {
            var origin = shape.Placement.Origin + offsets[shape.Id];

            return shape with { Placement = shape.Placement with { Origin = origin } };
        } );
    }

    /// <summary>Closer than this counts as there, so float rounding never records a step.</summary>
    private const float ArrangeTolerance = 0.001f;

    private static ImmutableArray<ArrangeItem> ArrangeItems( Scene scene, IEnumerable<ShapeId> ids, ShapeKindRegistry kinds, ShapeContext context )
    {
        var selected = SceneIndex
            .For( scene )
            .ExpandGroups( ids.ToHashSet( ) )
            .ToHashSet( );

        var blocked = LockedGroups( scene );
        var groups = scene
            .Shapes.Where( shape => selected.Contains( shape.Id ) )
            .GroupBy( shape => shape.Group is { } group ? group.Value : shape.Id.Value );

        var items = ImmutableArray.CreateBuilder<ArrangeItem>( );
        foreach ( var group in groups )
        {
            if ( kinds.SelectionBounds( group, context ) is { } bounds )
            {
                items.Add( new( [.. group.Select( shape => shape.Id )], bounds, group.All( shape => Editable( shape, blocked ) ) ) );
            }
        }

        return items.ToImmutable( );
    }
}
