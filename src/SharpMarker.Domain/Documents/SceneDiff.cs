using System.Collections.Immutable;

namespace SharpMarker.Domain;

public static class SceneEquality
{
    public static bool ShapeEquals( Shape left, Shape right, ShapeKindRegistry kinds ) => ReferenceEquals( left, right ) ||
                                                                                          left.GetType( ) == right.GetType( ) &&
                                                                                          kinds
                                                                                              .For( left )
                                                                                              .Equivalent( left, right );

    public static bool Equivalent( Scene left, Scene right, ShapeKindRegistry kinds ) => ReferenceEquals( left, right ) ||
                                                                                         SceneMetadata.From( left ) == SceneMetadata.From( right ) &&
                                                                                         left.Shapes.Length == right.Shapes.Length &&
                                                                                         left
                                                                                             .Shapes.Zip( right.Shapes )
                                                                                             .All( pair => ShapeEquals( pair.First, pair.Second, kinds ) );
}

public sealed record SceneMetadata( SceneId Id, BoardId Board, string Name, Background Background, int NextCallout, int NextArrowLabel )
{
    public ImmutableDictionary<ShapeId, string> QuestionNotes { get; init; } = ImmutableDictionary<ShapeId, string>.Empty;

    public ImmutableArray<ShapeId> QuestionMarkOrder { get; init; } = [];

    public ImmutableHashSet<ShapeId> UnnumberedQuestionMarks { get; init; } = ImmutableHashSet<ShapeId>.Empty;

    public static SceneMetadata From( Scene scene ) =>
        new( scene.Id, scene.Board, scene.Name, scene.Background, scene.NextCallout, scene.NextArrowLabel )
        {
            QuestionNotes = scene.QuestionNotes,
            QuestionMarkOrder = scene.QuestionMarkOrder,
            UnnumberedQuestionMarks = scene.UnnumberedQuestionMarks
        };

    public Scene WithShapes( ImmutableArray<Shape> shapes ) =>
        new( Id, Board, Name, Background, shapes, NextCallout, NextArrowLabel )
        {
            QuestionNotes = QuestionNotes,
            QuestionMarkOrder = QuestionMarkOrder,
            UnnumberedQuestionMarks = UnnumberedQuestionMarks
        };
}

public sealed record IndexedShape( int Index, Shape Shape );

public sealed record ShapeReplacement( Shape Before, Shape After );

public sealed record SceneDiff(
    SceneMetadata Before,
    SceneMetadata After,
    ImmutableArray<IndexedShape> Added,
    ImmutableArray<IndexedShape> Removed,
    ImmutableArray<ShapeReplacement> Replaced,
    ImmutableArray<ShapeId> BeforeOrder,
    ImmutableArray<ShapeId> AfterOrder )
{
    public SceneDiff Invert( ) => new( After, Before, Removed, Added, Replaced
        .Select( item => new ShapeReplacement( item.After, item.Before ) )
        .ToImmutableArray( ), AfterOrder, BeforeOrder );

    public static SceneDiff Between( Scene before, Scene after, ShapeKindRegistry kinds )
    {
        if ( before.Id != after.Id )
        {
            throw new ArgumentException( "Diff cannot change scene identity." );
        }

        var positions = SceneIndex.For( before );
        var retained = new bool[before.Shapes.Length];
        var additions = new HashSet<ShapeId>( );
        var added = ImmutableArray.CreateBuilder<IndexedShape>( );
        var removed = ImmutableArray.CreateBuilder<IndexedShape>( );
        var replaced = ImmutableArray.CreateBuilder<ShapeReplacement>( );
        var last = -1;
        var reordered = false;
        for ( var index = 0; index < after.Shapes.Length; index++ )
        {
            var shape = after.Shapes[index];
            if ( !positions.TryGetPosition( shape.Id, out var previousIndex ) )
            {
                RecordAddition( additions, added, index, shape, nameof( after ) );

                continue;
            }

            if ( retained[previousIndex] )
            {
                throw new ArgumentException( "Shape ids must be unique.", nameof( after ) );
            }

            retained[previousIndex] = true;
            reordered |= previousIndex < last;
            last = previousIndex;
            var previous = before.Shapes[previousIndex];
            if ( !SceneEquality.ShapeEquals( previous, shape, kinds ) )
            {
                replaced.Add( new( previous, shape ) );
            }
        }

        for ( var index = 0; index < before.Shapes.Length; index++ )
        {
            if ( !retained[index] )
            {
                removed.Add( new( index, before.Shapes[index] ) );
            }
        }

        return new( SceneMetadata.From( before ), SceneMetadata.From( after ), added.ToImmutable( ), removed.ToImmutable( ), replaced.ToImmutable( ),
            reordered ? OrderOf( before ) : [], reordered ? OrderOf( after ) : [] );
    }

    private static ImmutableArray<ShapeId> OrderOf( Scene scene ) => [.. scene.Shapes.Select( shape => shape.Id )];

    private static void RecordAddition( HashSet<ShapeId> ids, ImmutableArray<IndexedShape>.Builder added, int index, Shape shape, string parameterName )
    {
        if ( !ids.Add( shape.Id ) )
        {
            throw new ArgumentException( "Shape ids must be unique.", parameterName );
        }

        added.Add( new( index, shape ) );
    }

    public EditResult<Scene> Apply( Scene scene, ShapeKindRegistry kinds )
    {
        if ( SceneMetadata.From( scene ) != Before || Before.Id != After.Id )
        {
            return new( scene, EditRefusal.InvalidHistory );
        }

        var map = scene.Shapes.ToDictionary( shape => shape.Id );
        if ( !CheckVersions( scene, kinds, map ) )
        {
            return new( scene, EditRefusal.InvalidHistory );
        }

        foreach ( var item in Removed )
        {
            if ( !map.Remove( item.Shape.Id ) )
            {
                return new( scene, EditRefusal.InvalidHistory );
            }
        }

        foreach ( var item in Replaced )
        {
            map[item.Before.Id] = item.After;
        }

        foreach ( var item in Added )
        {
            if ( !map.TryAdd( item.Shape.Id, item.Shape ) )
            {
                return new( scene, EditRefusal.InvalidHistory );
            }
        }

        ImmutableArray<Shape> shapes;
        if ( !BeforeOrder.IsEmpty || !AfterOrder.IsEmpty )
        {
            if ( !BeforeOrder.SequenceEqual( scene.Shapes.Select( shape => shape.Id ) ) ||
                 AfterOrder.Length != map.Count ||
                 AfterOrder
                     .Distinct( )
                     .Count( ) !=
                 map.Count ||
                 AfterOrder.Any( id => !map.ContainsKey( id ) ) )
            {
                return new( scene, EditRefusal.InvalidHistory );
            }

            shapes = AfterOrder
                .Select( id => map[id] )
                .ToImmutableArray( );
        }
        else
        {
            var builder = ImmutableArray.CreateBuilder<Shape>( map.Count );
            foreach ( var shape in scene.Shapes )
            {
                if ( map.TryGetValue( shape.Id, out var retained ) )
                {
                    builder.Add( retained );
                }
            }

            foreach ( var item in Added.OrderBy( item => item.Index ) )
            {
                if ( item.Index < 0 || item.Index > builder.Count )
                {
                    return new( scene, EditRefusal.InvalidHistory );
                }

                builder.Insert( item.Index, item.Shape );
            }

            shapes = builder.DrainToImmutable( );
        }

        // Indices are part of the serialized contract, including reordered additions.
        foreach ( var item in Added )
        {
            if ( item.Index < 0 || item.Index >= shapes.Length || shapes[item.Index].Id != item.Shape.Id )
            {
                return new( scene, EditRefusal.InvalidHistory );
            }
        }

        return new( After.WithShapes( shapes ) );
    }

    private bool CheckVersions( Scene scene, ShapeKindRegistry kinds, Dictionary<ShapeId, Shape> map )
    {
        var changed = new HashSet<ShapeId>( );
        foreach ( var item in Removed )
        {
            if ( !changed.Add( item.Shape.Id ) ||
                 item.Index < 0 ||
                 item.Index >= scene.Shapes.Length ||
                 !SceneEquality.ShapeEquals( scene.Shapes[item.Index], item.Shape, kinds ) )
            {
                return false;
            }
        }

        foreach ( var item in Replaced )
        {
            if ( item.Before.Id != item.After.Id ||
                 !changed.Add( item.Before.Id ) ||
                 !map.TryGetValue( item.Before.Id, out var existing ) ||
                 !SceneEquality.ShapeEquals( existing, item.Before, kinds ) )
            {
                return false;
            }
        }

        return true;
    }
}
