using System.Collections.Immutable;

namespace SharpMarker.Domain;

public static partial class SceneEdits
{
    public static EditResult<Scene> Add( Scene scene, IEnumerable<Shape> shapes )
    {
        var additions = shapes.ToArray( );
        if ( additions.Length == 0 )
        {
            return new( scene, EditRefusal.NoSelection );
        }

        var ids = scene
            .Shapes.Select( shape => shape.Id )
            .ToHashSet( );

        if ( additions.Any( shape => !ids.Add( shape.Id ) ) )
        {
            return new( scene, EditRefusal.DuplicateId );
        }

        var builder = ImmutableArray.CreateBuilder<Shape>( scene.Shapes.Length + additions.Length );
        builder.AddRange( scene.Shapes );
        builder.AddRange( additions );

        return Finish( scene, builder );
    }

    public static EditResult<Scene> Transform( Scene scene, IEnumerable<ShapeId> ids, Func<Shape, Shape> transform ) => Apply( scene, ids,
        shape => transform( shape ), expand: true );

    public static EditResult<Scene> Move( Scene scene, IEnumerable<ShapeId> ids, Vector2 delta )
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
        if ( scene.Shapes.Any( shape => selected.Contains( shape.Id ) && Editable( shape, blocked ) && !CanOffset( shape, delta ) ) )
        {
            return new( scene, EditRefusal.InvalidValue );
        }

        return Transform( scene, selected, shape => shape with { Placement = shape.Placement with { Origin = shape.Placement.Origin + delta } } );
    }

    private static bool CanOffset( Shape shape, Vector2 delta ) =>
        Coordinate.Editable( shape.Placement.Origin.X + delta.X ) && Coordinate.Editable( shape.Placement.Origin.Y + delta.Y );

    public static EditResult<Scene> Restyle( Scene scene, IEnumerable<ShapeId> ids, Style style ) =>
        Transform( scene, ids, shape => shape with { Style = style } );

    public static EditResult<Scene> Remove( Scene scene, IEnumerable<ShapeId> ids ) => Apply( scene, ids, _ => null, expand: true );

    public static EditResult<Scene> Replace( Scene scene, IEnumerable<Shape> replacements )
    {
        var items = replacements.ToArray( );
        if ( items
                 .Select( item => item.Id )
                 .Distinct( )
                 .Count( ) !=
             items.Length )
        {
            return new( scene, EditRefusal.DuplicateId );
        }

        var map = items.ToDictionary( item => item.Id );

        return Apply( scene, map.Keys, shape => map[shape.Id] );
    }

    /// <summary>Replaces each listed shape, at its own z-position, by its ordered pieces; an empty list removes it.</summary>
    public static EditResult<Scene> Split( Scene scene, IReadOnlyDictionary<ShapeId, ImmutableArray<Shape>> pieces )
    {
        if ( pieces.Count == 0 )
        {
            return new( scene, EditRefusal.NoSelection );
        }

        var index = SceneIndex.For( scene );
        if ( pieces.Keys.Any( id => !index.TryGet( id, out _ ) ) )
        {
            return new( scene, EditRefusal.MissingTarget );
        }

        var blocked = LockedGroups( scene );
        if ( scene.Shapes.Any( shape => pieces.ContainsKey( shape.Id ) && !Editable( shape, blocked ) ) )
        {
            return new( scene, EditRefusal.AllLocked );
        }

        var ids = scene
            .Shapes.Where( shape => !pieces.ContainsKey( shape.Id ) )
            .Select( shape => shape.Id )
            .ToHashSet( );

        if ( pieces.Values.Any( replacement => replacement.IsDefault || replacement.Any( piece => !ids.Add( piece.Id ) ) ) )
        {
            return new( scene, EditRefusal.DuplicateId );
        }

        var builder = ImmutableArray.CreateBuilder<Shape>( ids.Count );
        foreach ( var shape in scene.Shapes )
        {
            if ( pieces.TryGetValue( shape.Id, out var replacement ) )
            {
                builder.AddRange( replacement );
            }
            else
            {
                builder.Add( shape );
            }
        }

        return Finish( scene, builder );
    }

    public static EditResult<Scene> SetText( Scene scene, ShapeId id, string text, ShapeKindRegistry registry, ShapeContext context )
    {
        if ( !SceneIndex
                .For( scene )
                .TryGet( id, out var target ) )
        {
            return new( scene, EditRefusal.MissingTarget );
        }

        if ( text.Length > 10000 ||
             !registry
                 .For( target! )
                 .Capabilities.HasFlag( ShapeCapabilities.Text ) )
        {
            return new( scene, EditRefusal.InvalidValue );
        }

        return Apply( scene, [id], shape => text.Length == 0
            ? null
            : registry
                .For( shape )
                .SetProperty( shape, new( DrawingPropertyNames.Text ), new PropertyValue.Text( text ), context ) );
    }

    private static EditResult<Scene> Apply( Scene scene, IEnumerable<ShapeId> ids, Func<Shape, Shape?> transform, bool expand = false, bool metadata = false )
    {
        var selected = ids.ToHashSet( );
        var index = SceneIndex.For( scene );
        if ( selected.Count == 0 )
        {
            return new( scene, EditRefusal.NoSelection );
        }

        if ( selected.Any( id => !index.TryGet( id, out _ ) ) )
        {
            return new( scene, EditRefusal.MissingTarget );
        }

        if ( expand )
        {
            selected = index
                .ExpandGroups( selected )
                .ToHashSet( );
        }

        var blocked = LockedGroups( scene );
        if ( !metadata && !scene.Shapes.Any( shape => selected.Contains( shape.Id ) && Editable( shape, blocked ) ) )
        {
            return new( scene, EditRefusal.AllLocked );
        }

        var builder = ImmutableArray.CreateBuilder<Shape>( scene.Shapes.Length );
        foreach ( var shape in scene.Shapes )
        {
            var next = selected.Contains( shape.Id ) && (metadata || Editable( shape, blocked )) ? transform( shape ) : shape;
            if ( next is null )
            {
                continue;
            }

            if ( next.Id != shape.Id )
            {
                return new( scene, EditRefusal.InvalidValue );
            }

            builder.Add( next );
        }

        return Finish( scene, builder );
    }

    private static HashSet<GroupId> LockedGroups( Scene scene ) => scene
        .Shapes.Where( shape => shape is { Locked: true, Group: not null } )
        .Select( shape => shape.Group!.Value )
        .ToHashSet( );

    private static bool Editable( Shape shape, HashSet<GroupId> blocked ) => !shape.Locked && (shape.Group is null || !blocked.Contains( shape.Group.Value ));

    private static ImmutableArray<Shape>.Builder Build( IEnumerable<Shape> shapes )
    {
        var builder = ImmutableArray.CreateBuilder<Shape>( );
        builder.AddRange( shapes );

        return builder;
    }

    private static EditResult<Scene> Finish( Scene scene, ImmutableArray<Shape>.Builder builder )
    {
        var counts = new Dictionary<GroupId, int>( );
        foreach ( var shape in builder )
        {
            if ( shape.Group is { } group )
            {
                counts[group] = counts.GetValueOrDefault( group ) + 1;
            }
        }

        for ( var i = 0; i < builder.Count; i++ )
        {
            if ( builder[i].Group is { } group && counts[group] < 2 )
            {
                builder[i] = builder[i] with { Group = null };
            }
        }

        if ( builder.Count == scene.Shapes.Length && builder.SequenceEqual( scene.Shapes ) )
        {
            return new( scene, EditRefusal.NoChange );
        }

        return new( scene with { Shapes = builder.Count == builder.Capacity ? builder.MoveToImmutable( ) : builder.ToImmutable( ) } );
    }

    public static EditResult<Scene> Clear( Scene scene )
    {
        if ( scene.Shapes.IsEmpty )
        {
            return new( scene, scene.Background is ImageBackground ? EditRefusal.NoDrawingsWithImage : EditRefusal.NoDrawings );
        }

        var blocked = LockedGroups( scene );
        if ( !scene.Shapes.Any( shape => Editable( shape, blocked ) ) )
        {
            return new( scene, EditRefusal.AllLocked );
        }

        var builder = ImmutableArray.CreateBuilder<Shape>( );
        builder.AddRange( scene.Shapes.Where( shape => !Editable( shape, blocked ) ) );

        return Finish( scene, builder );
    }

    public static EditResult<Scene> Lock( Scene scene, IEnumerable<ShapeId> ids ) =>
        Apply( scene, ids, shape => shape.Locked ? shape : shape with { Locked = true }, expand: true, metadata: true );

    public static EditResult<Scene> Unlock( Scene scene, IEnumerable<ShapeId> ids )
    {
        var result = Apply( scene, ids, shape => shape.Locked ? shape with { Locked = false } : shape, expand: true, metadata: true );

        return result.Refusal == EditRefusal.NoChange ? new( scene, EditRefusal.NothingLocked ) : result;
    }

    public static EditResult<Scene> Ungroup( Scene scene, IEnumerable<ShapeId> ids ) => Apply( scene, ids,
        shape => shape.Group is null ? shape : shape with { Group = null }, expand: true, metadata: true );

    public static EditResult<Scene> Group( Scene scene, IEnumerable<ShapeId> ids )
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

        if ( selected.Count > 0 && items.Length == 0 )
        {
            return new( scene, EditRefusal.AllLocked );
        }

        if ( items.Any( shape => shape.Group.HasValue ) )
        {
            return new( scene, EditRefusal.AlreadyGrouped );
        }

        if ( items.Length < 2 )
        {
            return new( scene, EditRefusal.NeedTwoObjects );
        }

        selected = items
            .Select( shape => shape.Id )
            .ToHashSet( );

        var group = GroupId.New( );
        var frontmost = Enumerable
            .Range( 0, scene.Shapes.Length )
            .Last( i => selected.Contains( scene.Shapes[i].Id ) );

        var insertion = scene
            .Shapes.Take( frontmost + 1 )
            .Count( shape => !selected.Contains( shape.Id ) );

        var list = scene
            .Shapes.Where( shape => !selected.Contains( shape.Id ) )
            .ToList( );

        list.InsertRange( insertion, items.Select( shape => shape with { Group = group } ) );

        return Finish( scene, Build( list ) );
    }

    public static EditResult<Scene> Reorder( Scene scene, IEnumerable<ShapeId> ids, OrderOperation operation )
    {
        if ( !Enum.IsDefined( operation ) )
        {
            return new( scene, EditRefusal.InvalidValue );
        }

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
        selected.IntersectWith( scene
            .Shapes.Where( shape => Editable( shape, blocked ) )
            .Select( shape => shape.Id ) );

        if ( selected.Count == 0 )
        {
            return new( scene, EditRefusal.AllLocked );
        }

        IEnumerable<Shape> ordered;
        if ( operation == OrderOperation.ToFront )
        {
            ordered = scene
                .Shapes.Where( shape => !selected.Contains( shape.Id ) )
                .Concat( scene.Shapes.Where( shape => selected.Contains( shape.Id ) ) );
        }
        else if ( operation == OrderOperation.ToBack )
        {
            ordered = scene
                .Shapes.Where( shape => selected.Contains( shape.Id ) )
                .Concat( scene.Shapes.Where( shape => !selected.Contains( shape.Id ) ) );
        }
        else
        {
            var blocks = new List<List<Shape>>( );
            foreach ( var shape in scene.Shapes )
            {
                if ( shape.Group is { } group && blocks.Count > 0 && blocks[^1][0].Group == group )
                {
                    blocks[^1]
                        .Add( shape );
                }
                else
                {
                    blocks.Add( [shape] );
                }
            }

            var forward = operation == OrderOperation.Forward;
            for ( var i = forward ? blocks.Count - 2 : 1; forward ? i >= 0 : i < blocks.Count; i += forward ? -1 : 1 )
            {
                var neighbor = forward ? i + 1 : i - 1;
                if ( selected.Contains( blocks[i][0].Id ) && !selected.Contains( blocks[neighbor][0].Id ) )
                {
                    (blocks[i], blocks[neighbor]) = (blocks[neighbor], blocks[i]);
                }
            }

            ordered = blocks.SelectMany( block => block );
        }

        return Finish( scene, Build( ordered ) );
    }
}
