using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed class HistoryContractTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    [Fact]
    public void RandomEditsUndoToStartRedoToEndAndReplayInvertibleDiffs( )
    {
        Gen
            .Int[0, 6]
            .Array[0, 60]
            .Sample( operations =>
            {
                var session = Session.Create( );
                var start = session.Document.Scenes[0];
                var current = start;
                foreach ( var operation in operations )
                {
                    var edited = operation switch
                    {
                        0 => SceneEdits.Add( current, [DocumentContractTests.Box( )] ),
                        1 => SceneEdits.Remove( current, current
                            .Shapes.Take( 1 )
                            .Select( shape => shape.Id ) ),
                        2 => SceneEdits.Move( current, current.Shapes.Select( shape => shape.Id ), new Vector2( 1, -2 ) ),
                        3 => SceneEdits.Restyle( current, current.Shapes.Select( shape => shape.Id ), DocumentContractTests.Box( )
                                .Style with
                        {
                            Width = 7
                        } ),
                        5 => SceneEdits.Add( current, [
                            new TextShape
                            {
                                Id = ShapeId.New( ),
                                Placement = default,
                                Style = DocumentContractTests.Box( )
                                    .Style,
                                Text = "Hello",
                                TextStyle = new( "Sans", 14 )
                            }
                        ] ),
                        6 => new EditResult<Scene>( current with { Name = "Renamed " + current.Shapes.Length } ),
                        _ => SceneEdits.Reorder( current, current
                            .Shapes.Take( 1 )
                            .Select( shape => shape.Id ), OrderOperation.ToFront )
                    };

                    if ( !edited.Success )
                    {
                        continue;
                    }

                    var diff = SceneDiff.Between( current, edited.Value, Kinds );
                    var twice = diff
                        .Invert( )
                        .Invert( );

                    Assert.Equal( diff.Before, twice.Before );
                    Assert.Equal( diff.After, twice.After );
                    Assert.True( diff.Added.SequenceEqual( twice.Added ) &&
                                 diff.Removed.SequenceEqual( twice.Removed ) &&
                                 diff.Replaced.SequenceEqual( twice.Replaced ) );

                    Assert.True( diff.BeforeOrder.SequenceEqual( twice.BeforeOrder ) && diff.AfterOrder.SequenceEqual( twice.AfterOrder ) );
                    Assert.True( SceneEquality.Equivalent( edited.Value, diff.Apply( current, Kinds )
                        .Value, Kinds ) );

                    Assert.True( SceneEquality.Equivalent( current, diff
                        .Invert( )
                        .Apply( edited.Value, Kinds )
                        .Value, Kinds ) );

                    Assert.True( SceneEquality.Equivalent( edited.Value, diff
                        .Invert( )
                        .Invert( )
                        .Apply( current, Kinds )
                        .Value, Kinds ) );

                    session = HistoryEdits.Commit( session, current.Id, edited.Value, "Edit", Kinds ).Value;

                    current = edited.Value;
                }

                var end = current;
                while ( session.Histories[start.Id].Undo.Length > 0 )
                {
                    session = HistoryEdits.Undo( session, start.Id, Kinds ).Value;
                }

                Assert.True( SceneEquality.Equivalent( start, session.Document.Scenes[0], Kinds ) );
                while ( session.Histories[start.Id].Redo.Length > 0 )
                {
                    session = HistoryEdits.Redo( session, start.Id, Kinds ).Value;
                }

                Assert.True( SceneEquality.Equivalent( end, session.Document.Scenes[0], Kinds ) );
            }, iter: 200 );
    }

    [Fact]
    public void MixedAddRemoveReplacementAndOrderReplayWithoutLosingIndicesOrCounters( )
    {
        var a = DocumentContractTests.Box( );
        var b = DocumentContractTests.Box( );
        var c = DocumentContractTests.Box( );
        var d = DocumentContractTests.Box( );
        var e = DocumentContractTests.Box( );
        var before = Scene.Create( "Before" ) with { Shapes = [a, b, c], NextCallout = 8 };
        var after = before with
        {
            Name = "After",
            Shapes = [e, c with { Locked = true }, d, a],
            NextCallout = 2,
            NextArrowLabel = 3
        };

        var diff = SceneDiff.Between( before, after, Kinds );
        Assert.True( SceneEquality.Equivalent( after, diff.Apply( before, Kinds )
            .Value, Kinds ) );

        Assert.True( SceneEquality.Equivalent( before, diff
            .Invert( )
            .Apply( after, Kinds )
            .Value, Kinds ) );

        var session = Session.Create( );
        var empty = session.Document.Scenes[0];
        var drawn = SceneEdits.Add( empty, [a] ).Value;

        session = HistoryEdits.Commit( session, empty.Id, drawn, "Add", Kinds, "gesture" ).Value;

        session = HistoryEdits.Commit( session, empty.Id, empty, "Remove", Kinds, "gesture" ).Value;

        Assert.Empty( session.Histories[empty.Id].Undo );
    }

    [Fact]
    public void SquashUsesExplicitGestureKeyAndCancelsNetZeroAndNewCommitClearsRedo( )
    {
        Gen
            .Int[-20, 20]
            .Array[1, 40]
            .Sample( deltas =>
            {
                var session = Session.Create( );
                var scene = session.Document.Scenes[0] with { Shapes = [DocumentContractTests.Box( )] };
                session = session with { Document = session.Document with { Scenes = [scene] } };
                foreach ( var delta in deltas )
                {
                    var before = session.Document.Scenes[0];
                    var next = SceneEdits.Move( before, [scene.Shapes[0].Id], new Vector2( delta, 0 ) ).Value;

                    session = HistoryEdits.Commit( session, scene.Id, next, "localized label", Kinds, "gesture-1" ).Value;
                }

                Assert.Equal( new Point2( deltas.Sum( ), 0 ), session
                    .Document.Scenes[0]
                    .Shapes[0].Placement.Origin );

                Assert.Equal( deltas.Sum( ) == 0 ? 0 : 1, session.Histories[scene.Id].Undo.Length );
                if ( deltas.Sum( ) == 0 )
                {
                    return;
                }

                session = HistoryEdits.Undo( session, scene.Id, Kinds ).Value;

                var nextEdit = SceneEdits.Move( session.Document.Scenes[0], [scene.Shapes[0].Id], new Vector2( 1, 0 ) ).Value;

                session = HistoryEdits.Commit( session, scene.Id, nextEdit, "new edit", Kinds ).Value;

                Assert.Empty( session.Histories[scene.Id].Redo );
            }, iter: 100 );
    }

    [Fact]
    public void CapDropsOldestOnlyAndDoesNotAffectOtherScenes( )
    {
        Gen
            .Int[3, 20]
            .Sample( count =>
            {
                var session = DocumentEdits.Create( Session.Create( ) ).Value;

                var id = session.Document.Scenes[0].Id;
                for ( var i = 0; i < count; i++ )
                {
                    var next = SceneEdits.PlaceCallout( session.Document.Scenes[0], default, DocumentContractTests.Box( )
                            .Style ).Value;

                    session = HistoryEdits.Commit( session, id, next, "Place", Kinds, cap: 3 ).Value;
                }

                Assert.Equal( 3, session.Histories[id].Undo.Length );
                Assert.Equal( count - 3, session
                    .Histories[id]
                    .Undo[0].Before.Shapes.Length );

                Assert.Equal( count, session
                    .Histories[id]
                    .Undo[^1].After.Shapes.Length );

                Assert.Empty( session.Histories[session.Document.Scenes[1].Id].Undo );
                for ( var i = 0; i < 3; i++ )
                {
                    session = HistoryEdits.Undo( session, id, Kinds ).Value;
                }

                Assert.Equal( count - 3, session.Document.Scenes[0].Shapes.Length );
            } );
    }

    [Fact]
    public void StructuralComparisonIncludesGeometryAndDiffChecksEveryOldVersionAtomically( )
    {
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Style = DocumentContractTests.Box( )
                .Style,
            Placement = default,
            Points = [new( 1, 2 ), new( 3, 4 )],
            Pressure = [0.2f, 0.8f]
        };

        var a = Scene.Create( "Scene" ) with { Shapes = [stroke, DocumentContractTests.Box( )] };
        var copy = a with
        {
            Shapes =
            [
                stroke with
                {
                    Points = stroke
                        .Points.ToArray( )
                        .ToImmutableArray( ),
                    Pressure = stroke.Pressure!
                        .Value.ToArray( )
                        .ToImmutableArray( )
                },
                a.Shapes[1]
            ]
        };

        Assert.True( SceneEquality.Equivalent( a, copy, Kinds ) );
        Assert.False( SceneEquality.Equivalent( a, copy with { Shapes = [stroke with { Points = [new( 9, 9 )] }, a.Shapes[1]] }, Kinds ) );
        var b = a with
        {
            Shapes = [a.Shapes[1] with { Style = stroke.Style with { Width = 8 } }, stroke with { Style = stroke.Style with { Width = 9 } }],
            NextCallout = 7,
            NextArrowLabel = 5,
            Background = new ImageBackground( new( new string( 'c', 64 ) ) ) { Frame = new( 0, 0, 10, 10 ), Underlay = new Rgba( 1, 2, 3 ) }
        };

        var diff = SceneDiff.Between( a, b, Kinds );
        Assert.True( SceneEquality.Equivalent( b, diff.Apply( copy, Kinds )
            .Value, Kinds ) );

        var stale = a with { Shapes = [stroke, a.Shapes[1] with { Locked = true }] };
        var refused = diff.Apply( stale, Kinds );
        Assert.Equal( EditRefusal.InvalidHistory, refused.Refusal );
        Assert.Same( stale, refused.Value );
        var empty = Session.Create( );
        Assert.Equal( EditRefusal.NoHistory, HistoryEdits.Undo( empty, empty.Document.ActiveScene, Kinds )
            .Refusal );
    }
}
