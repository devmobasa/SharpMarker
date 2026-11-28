using System.Collections.Immutable;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class HistoryPoolRecoveryTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    [Fact]
    public void DamagedOldVersionTruncatesOnlyItsSceneAtTheFirstAffectedStep( )
    {
        var (session, picture) = Session
            .Create( )
            .WithPicture( );

        var id = session.Document.ActiveScene;
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = session.Tools.StyleFor( Tool.Pen ),
            Points = [new( 0, 0 ), new( 1, 1 )]
        };

        session = HistoryEdits.Commit( session, id, session.Document.Scenes[0] with { Shapes = [stroke] }, "Draw", Kinds ).Value;

        for ( var i = 0; i < 3; i++ )
        {
            var next = SceneEdits.Restyle( session.Document.Scenes[0], [stroke.Id], stroke.Style with { Width = i + 10 } ).Value;

            session = HistoryEdits.Commit( session, id, next, "Style", Kinds ).Value;
        }

        session = DocumentEdits.Create( session ).Value;

        var other = session.Document.ActiveScene;
        session = DocumentEdits.SetBackground( session, other, picture, Kinds ).Value;

        var root = JsonNode.Parse( SessionCodec.Encode( session, 0, "Demo.assets", DateTimeOffset.UnixEpoch ) )!;
        var undo = root["history"]!["scenes"]![id.Value.ToString( "D" )]!["undo"]!.AsArray( );
        var oldest = undo[0]!["changes"]![0]!["after"]!.GetValue<string>( );
        root["history"]!["shapePool"]![oldest]!["placement"]!["x"] = 123.0;
        var loaded = SessionCodec.Decode( System.Text.Encoding.UTF8.GetBytes( root.ToJsonString( ) ) );
        Assert.True( loaded.Success );
        Assert.Equal( 2, loaded.Value!.Session.Histories[id].Undo.Length );
        Assert.Single( loaded.Value.Session.Histories[other].Undo );
        Assert.Contains( loaded.HistoryWarnings, warning => warning.Scene == id );
        var replay = HistoryEdits.Undo( loaded.Value.Session, id, Kinds );
        Assert.True( replay.Success );
        Assert.True( HistoryEdits.Undo( replay.Value, id, Kinds )
            .Success );
    }
}
