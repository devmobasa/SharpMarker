using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Domain.Tests;

public sealed class HistoryUndoRedoTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    [Fact]
    public void SquashedGestureUndoReturnsToPreGestureState( )
    {
        Gen
            .Int[1, 20]
            .Array[1, 20]
            .Sample( deltas =>
            {
                var session = Session.Create( );
                var box = DocumentContractTests.Box( );
                var before = session.Document.Scenes[0] with { Shapes = [box] };
                session = session with { Document = session.Document with { Scenes = [before] } };
                foreach ( var delta in deltas )
                {
                    var next = SceneEdits.Move( session.Document.Scenes[0], [box.Id], new( delta, 0 ) ).Value;

                    session = HistoryEdits.Commit( session, before.Id, next, "Nudge", Kinds, "gesture" ).Value;
                }

                Assert.Single( session.Histories[before.Id].Undo );
                var undone = HistoryEdits.Undo( session, before.Id, Kinds );
                Assert.True( SceneEquality.Equivalent( before, undone.Value.Document.Scenes[0], Kinds ) );
            }, iter: 300 );
    }

    private static readonly Style S = new( new Rgba( 255, 0, 0 ), 2, null, 1, LineCap.Round, LineJoin.Round );

    // R4: a gesture started after an undo must still squash into one step (rule not too strict).
    [Fact]
    public void R4_SquashAfterUndoStillSquashes( )
    {
        var session = Session.Create( );
        var id = session.Document.ActiveScene;
        var box = DocumentContractTests.Box( );
        session = HistoryEdits.Commit( session, id, SceneEdits.Add( session.Document.Scenes[0], [box] )
                .Value, "Add", Kinds ).Value;

        session = HistoryEdits.Commit( session, id, SceneEdits.Restyle( session.Document.Scenes[0], [box.Id], S )
                .Value, "Style", Kinds ).Value;

        session = HistoryEdits.Undo( session, id, Kinds ).Value;

        for ( var i = 0; i < 5; i++ )
        {
            session = HistoryEdits.Commit( session, id, SceneEdits.Move( session.Document.Scenes[0], [box.Id], new Vector2( 1, 0 ) )
                    .Value, "Drag", Kinds, "g" ).Value;
        }

        Assert.Equal( 2, session.Histories[id].Undo.Length );
        Assert.Empty( session.Histories[id].Redo );
    }

    [Fact]
    public void HistoryDepthCannotExceedTheMaximumEvenWithLargerRequestedCap( )
    {
        var session = Session.Create( );
        var id = session.Document.ActiveScene;
        var box = DocumentContractTests.Box( );
        session = HistoryEdits.Commit( session, id, SceneEdits.Add( session.Document.Scenes[0], [box] )
                .Value, "Add", Kinds ).Value;

        for ( var i = 0; i < HistoryEdits.MaximumSteps + 50; i++ )
        {
            var scene = SceneEdits.Move( session.Document.Scenes[0], [box.Id], new( 1, 0 ) ).Value;

            session = HistoryEdits.Commit( session, id, scene, "Move", Kinds, cap: HistoryEdits.MaximumSteps * 5 ).Value;
        }

        Assert.Equal( HistoryEdits.MaximumSteps, session.Histories[id].Undo.Length );
    }

    [Fact]
    public void TextSquashActuallyMergesDifferentVersionsAndUndoRestoresOriginal( )
    {
        var session = Session.Create( );
        var text = new TextShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = session.Tools.StyleFor( Tool.Text ),
            Text = "before",
            TextStyle = session.Tools.Text
        };

        var scene = session.Document.Scenes[0] with { Shapes = [text] };
        session = session with { Document = session.Document with { Scenes = [scene] } };
        var context = new ShapeContext( new TestTextLayout( ), _ => null );
        foreach ( var value in new[] { "after one", "after two" } )
        {
            var edited = SceneEdits.SetText( session.Document.Scenes[0], text.Id, value, Kinds, context );
            Assert.True( edited.Success );
            session = HistoryEdits.Commit( session, scene.Id, edited.Value, "Text", Kinds, "typing" ).Value;
        }

        Assert.Single( session.Histories[scene.Id].Undo );
        Assert.Equal( "after two", Assert.IsType<TextShape>( session
                .Document.Scenes[0]
                .Shapes[0] )
            .Text );

        var undone = HistoryEdits.Undo( session, scene.Id, Kinds );
        Assert.Equal( "before", Assert.IsType<TextShape>( undone
                .Value.Document.Scenes[0]
                .Shapes[0] )
            .Text );
    }

    [Fact]
    public void P9_SquashDoesNotMergeAcrossUndo( )
    {
        var session = Session.Create( );
        var id = session.Document.ActiveScene;
        var box = DocumentContractTests.Box( );
        session = HistoryEdits.Commit( session, id, SceneEdits.Add( session.Document.Scenes[0], [box] )
                .Value, "Add", Kinds ).Value;

        var nudged = SceneEdits.Move( session.Document.Scenes[0], [box.Id], new Vector2( 1, 0 ) ).Value;

        session = HistoryEdits.Commit( session, id, nudged, "Nudge", Kinds, "nudge" )
            .Value; // A: x=1

        var styled = SceneEdits.Restyle( nudged, [box.Id], box.Style with { Width = 9 } ).Value;

        session = HistoryEdits.Commit( session, id, styled, "Style", Kinds ).Value;

        session = HistoryEdits.Undo( session, id, Kinds )
            .Value; // back to x=1

        var nudged2 = SceneEdits.Move( session.Document.Scenes[0], [box.Id], new Vector2( 1, 0 ) ).Value;

        session = HistoryEdits.Commit( session, id, nudged2, "Nudge", Kinds, "nudge" )
            .Value; // x=2

        session = HistoryEdits.Undo( session, id, Kinds ).Value;

        Assert.Equal( 1, session
            .Document.Scenes[0]
            .Shapes[0].Placement.Origin.X ); // should return to x=1
    }

    [Fact]
    public void P12_HistoryModel( )
    {
        Gen
            .Int[0, 8]
            .Array[0, 80]
            .Sample( ops =>
            {
                var session = Session.Create( );
                var id = session.Document.ActiveScene;
                var undo = new List<Scene>( );
                var redo = new List<Scene>( );
                foreach ( var op in ops )
                {
                    var cur = session.Document.Scenes[0];
                    if ( op == 4 )
                    {
                        var r = HistoryEdits.Undo( session, id, Kinds );
                        Assert.Equal( undo.Count == 0, !r.Success );
                        if ( r.Success )
                        {
                            redo.Add( cur );
                            var prev = undo[^1];
                            undo.RemoveAt( undo.Count - 1 );
                            Assert.True( SceneEquality.Equivalent( prev, r.Value.Document.Scenes[0], Kinds ) );
                            session = r.Value;
                        }

                        continue;
                    }

                    if ( op == 5 )
                    {
                        var r = HistoryEdits.Redo( session, id, Kinds );
                        Assert.Equal( redo.Count == 0, !r.Success );
                        if ( r.Success )
                        {
                            undo.Add( cur );
                            var nx = redo[^1];
                            redo.RemoveAt( redo.Count - 1 );
                            Assert.True( SceneEquality.Equivalent( nx, r.Value.Document.Scenes[0], Kinds ) );
                            session = r.Value;
                        }

                        continue;
                    }

                    var e = op switch
                    {
                        0 => SceneEdits.Add( cur, [DocumentContractTests.Box( )] ),
                        1 => SceneEdits.Remove( cur, cur
                            .Shapes.Take( 2 )
                            .Select( s => s.Id ) ),
                        2 => SceneEdits.Group( cur, cur.Shapes.Select( s => s.Id ) ),
                        3 => SceneEdits.Lock( cur, cur
                            .Shapes.Take( 1 )
                            .Select( s => s.Id ) ),
                        6 => SceneEdits.Clear( cur ),
                        7 => SceneEdits.PlaceCallout( cur, default, S ),
                        _ => SceneEdits.Paste( cur, cur.Shapes.Take( 2 ), new( 12, 12 ), Kinds ),
                    };

                    if ( !e.Success )
                    {
                        continue;
                    }

                    var c = HistoryEdits.Commit( session, id, e.Value, "e", Kinds, cap: 5 );
                    if ( !c.Success )
                    {
                        continue;
                    }

                    undo.Add( cur );
                    redo.Clear( );
                    if ( undo.Count > 5 )
                    {
                        undo.RemoveAt( 0 );
                    }

                    session = c.Value;
                    Assert.Equal( undo.Count, session.Histories[id].Undo.Length );
                    Assert.Empty( session.Histories[id].Redo );
                }
            }, iter: 500 );
    }
}
