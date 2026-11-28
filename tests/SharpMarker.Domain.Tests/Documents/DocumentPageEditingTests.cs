using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed class DocumentPageEditingTests
{

    [Fact]
    public void DuplicateSceneUsesCopyTwoForRepeatedOriginal( )
    {
        var session = Session.Create( );
        var id = session.Document.ActiveScene;
        var name = session.Document.Scenes[0].Name;
        session = DocumentEdits.Duplicate( session, id ).Value;

        session = DocumentEdits.Duplicate( session, id ).Value;

        Assert.Contains( session.Document.Scenes, scene => scene.Name == name + " copy 2" );
    }

    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static readonly Style S = new( new Rgba( 255, 0, 0 ), 2, null, 1, LineCap.Round, LineJoin.Round );

    // R5: background step + rename + undo/redo, and diff round trip of a background-only step.
    [Fact]
    public void R5_BackgroundStepWithRenameAndDiff( )
    {
        var session = Session.Create( );
        var id = session.Document.ActiveScene;
        var s0 = session.Document.Scenes[0];
        session = DocumentEdits.SetBackground( session, id, new BoardBackground( new Rgba( 9, 9, 9 ) ), Kinds ).Value;

        var s1 = session.Document.Scenes[0];
        var d = SceneDiff.Between( s0, s1, Kinds );
        Assert.True( SceneEquality.Equivalent( s1, d.Apply( s0, Kinds )
            .Value, Kinds ) );

        Assert.True( SceneEquality.Equivalent( s0, d
            .Invert( )
            .Apply( s1, Kinds )
            .Value, Kinds ) );

        session = DocumentEdits.Rename( session, id, "Renamed" ).Value;

        var undone = HistoryEdits.Undo( session, id, Kinds );
        Assert.Null( undone.Refusal );
        Assert.Equal( "Renamed", undone.Value.Document.Scenes[0].Name );
        Assert.IsType<InheritBackground>( undone.Value.Document.Scenes[0].Background );
        Assert.Null( HistoryEdits.Redo( undone.Value, id, Kinds )
            .Refusal );
    }

    // Background edits validate the changed scene independently of unrelated deleted scenes.
    [Fact]
    public void R6_SetBackgroundValidatesOnlyItsScene( )
    {
        var session = Session.Create( );
        var bad = Scene.Create( "Deleted" ) with
        {
            Shapes =
            [
                new CalloutShape
                {
                    Id = ShapeId.New( ),
                    Placement = default,
                    Style = S,
                    Number = 5
                }
            ]
        };

        session = session with { Document = session.Document with { DeletedScenes = [new( bad, 0, DateTimeOffset.UnixEpoch )] } };
        var r = DocumentEdits.SetBackground( session, session.Document.ActiveScene, new BoardBackground( new Rgba( 1, 2, 3 ) ), Kinds );
        Assert.Null( r.Refusal );
    }

    [Fact]
    public void P8_BackgroundChangeKeepsUndo( )
    {
        var session = Session.Create( );
        var s0 = session.Document.Scenes[0];
        var s1 = SceneEdits.Add( s0, [DocumentContractTests.Box( )] ).Value;

        session = HistoryEdits.Commit( session, s0.Id, s1, "Add", Kinds ).Value;

        var board = session.Document.Scenes[0] with { Background = new BoardBackground( new Rgba( 1, 1, 1 ) ) };
        session = DocumentEdits.SetBackground( session, s0.Id, board.Background, Kinds ).Value;

        var undone = HistoryEdits.Undo( session, s0.Id, Kinds );
        Assert.Null( undone.Refusal );
        Assert.IsType<InheritBackground>( undone.Value.Document.Scenes[0].Background );
        Assert.Single( undone.Value.Document.Scenes[0].Shapes );
        Assert.Empty( HistoryEdits
            .Undo( undone.Value, s0.Id, Kinds )
            .Value.Document.Scenes[0].Shapes );
    }
}
