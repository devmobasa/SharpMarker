using System.Collections.Immutable;

namespace Wayscriber.Domain;

public static partial class SceneEdits
{
    public static EditResult<Scene> Duplicate( Scene scene, IEnumerable<ShapeId> ids, Vector2 offset, ShapeKindRegistry registry )
    {
        var requested = ids.ToHashSet( );
        var index = SceneIndex.For( scene );
        if ( requested.Any( id => !index.TryGet( id, out _ ) ) )
        {
            return new( scene, EditRefusal.MissingTarget );
        }

        var selected = index
            .ExpandGroups( requested )
            .ToHashSet( );

        var blocked = LockedGroups( scene );
        var items = scene
            .Shapes.Where( shape => selected.Contains( shape.Id ) && Editable( shape, blocked ) )
            .ToArray( );

        return items.Length == 0 ? new( scene, EditRefusal.AllLocked ) : Paste( scene, items, offset, registry );
    }

    public static EditResult<Scene> Paste( Scene scene, IEnumerable<Shape> shapes, Vector2 offset, ShapeKindRegistry registry )
    {
        var counters = new ShapeCounters( scene.NextCallout, scene.NextArrowLabel );
        var groups = new Dictionary<GroupId, GroupId>( );
        var source = shapes.ToArray( );
        if ( source.Any( shape => !CanOffset( shape, offset ) ) )
        {
            return new( scene, EditRefusal.InvalidValue );
        }

        var inspections = source
            .Select( shape => registry
                .For( shape )
                .Inspect( shape, ImmutableDictionary<AssetId, AssetInfo>.Empty ) )
            .ToArray( );

        if ( ( long ) counters.NextCallout + inspections.Count( value => value.CalloutNumber is not null ) > int.MaxValue ||
             ( long ) counters.NextArrowLabel + inspections.Count( value => value.ArrowLabel is not null ) > int.MaxValue )
        {
            return new( scene, EditRefusal.CounterExhausted );
        }

        var copies = source
            .Select( shape => registry
                .For( shape )
                .AssignPasteCounters( Clone( shape, offset, groups, unlock: true ), ref counters ) )
            .ToArray( );

        var mapped = new Dictionary<ShapeId, ShapeId>( );
        for ( var index = 0; index < source.Length; index++ )
        {
            mapped[source[index].Id] = copies[index].Id;
        }

        var result = Add( scene, copies.Select( copy => Connectors.Remapped( copy, mapped ) ) );

        return result.Success ? new( result.Value with { NextCallout = counters.NextCallout, NextArrowLabel = counters.NextArrowLabel } ) : result;
    }

    /// <summary>A whole page's shapes as copies: groups stay groups, and arrows stay attached to the copies of their targets.</summary>
    internal static ImmutableArray<Shape> ClonePage( ImmutableArray<Shape> shapes )
    {
        var groups = new Dictionary<GroupId, GroupId>( );
        var mapped = new Dictionary<ShapeId, ShapeId>( );
        var copies = new Shape[shapes.Length];
        for ( var index = 0; index < shapes.Length; index++ )
        {
            copies[index] = Clone( shapes[index], default, groups, unlock: false );
            mapped[shapes[index].Id] = copies[index].Id;
        }

        return [.. copies.Select( copy => Connectors.Remapped( copy, mapped ) )];
    }

    internal static Shape Clone( Shape shape, Vector2 offset, Dictionary<GroupId, GroupId> groups, bool unlock )
    {
        GroupId? group = null;
        if ( shape.Group is { } source )
        {
            if ( !groups.TryGetValue( source, out var mapped ) )
            {
                groups[source] = mapped = GroupId.New( );
            }

            group = mapped;
        }

        return shape with
        {
            Id = ShapeId.New( ),
            Group = group,
            Locked = !unlock && shape.Locked,
            Placement = shape.Placement with { Origin = shape.Placement.Origin + offset }
        };
    }

    public static EditResult<Scene> PlaceCallout( Scene scene, Point2 point, Style style, float radius = CalloutLimits.DefaultRadius )
    {
        if ( !float.IsFinite( radius ) || radius is < CalloutLimits.MinimumRadius or > CalloutLimits.MaximumRadius )
        {
            return new( scene, EditRefusal.InvalidValue );
        }

        if ( scene.NextCallout == int.MaxValue )
        {
            return new( scene, EditRefusal.CounterExhausted );
        }

        var result = Add( scene, [
            new CalloutShape
            {
                Id = ShapeId.New( ),
                Placement = new( point, 0 ),
                Style = style,
                Number = scene.NextCallout,
                Radius = radius
            }
        ] );

        return result.Success ? new( result.Value with { NextCallout = scene.NextCallout + 1 } ) : result;
    }
}
