using System.Collections.Immutable;
using System.Text;
using System.Text.Json.Nodes;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class HistoryPersistenceTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private static Session Drawing( int edits = 60 )
    {
        var session = Session.Create( );
        var scene = session.Document.Scenes[0];
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = session.Tools.StyleFor( Tool.Pen ),
            Points = Enumerable
                .Range( 0, 10000 )
                .Select( i => new Point2( i, i % 100 ) )
                .ToImmutableArray( ),
            Pressure = Enumerable
                .Repeat( 0.5f, 10000 )
                .ToImmutableArray( )
        };

        session = HistoryEdits.Commit( session, scene.Id, scene with { Shapes = [stroke] }, "Draw", Kinds ).Value;

        for ( var i = 0; i < edits; i++ )
        {
            var current = session.Document.Scenes[0];
            var next = SceneEdits.Restyle( current, [stroke.Id], stroke.Style with { Width = i + 1 } ).Value;

            session = HistoryEdits.Commit( session, scene.Id, next, "Style", Kinds ).Value;
        }

        return session;
    }

    [Fact]
    public void StyleHistoryStoresGeometryOnceCapsAtFiftyAndSharesGeometryAfterRestart( )
    {
        var original = Drawing( );
        var bytes = SessionCodec.Encode( original, 3, "Demo.assets", DateTimeOffset.UnixEpoch );
        var root = JsonNode.Parse( bytes )!;
        Assert.Single( root["geometryPool"]!.AsObject( ) );
        Assert.True( bytes.Length < 350000 );
        var loaded = SessionCodec.Decode( bytes );
        Assert.True( loaded.Success );
        var session = loaded.Value!.Session;
        var id = session.Document.ActiveScene;
        Assert.Equal( 50, session.Histories[id].Undo.Length );
        var current = ( StrokeShape ) session
            .Document.Scenes[0]
            .Shapes[0];

        var oldest = ( StrokeShape ) session
            .Histories[id]
            .Undo[0]
            .Before.Shapes[0];

        Assert.True( current.Points == oldest.Points );
        Assert.True( current.Pressure == oldest.Pressure );
        for ( var i = 0; i < 50; i++ )
        {
            session = HistoryEdits.Undo( session, id, Kinds ).Value;
        }

        Assert.Equal( 10, session
            .Document.Scenes[0]
            .Shapes[0].Style.Width );

        for ( var i = 0; i < 50; i++ )
        {
            session = HistoryEdits.Redo( session, id, Kinds ).Value;
        }

        Assert.True( SceneEquality.Equivalent( original.Document.Scenes[0], session.Document.Scenes[0], Kinds ) );
    }

    [Theory]
    [InlineData( "version" )]
    [InlineData( "index" )]
    [InlineData( "type" )]
    public void BadOlderStepTruncatesThereAndKeepsCurrentDrawingAndNewerHistory( string mutation )
    {
        var original = Drawing( 2 );
        var root = JsonNode.Parse( SessionCodec.Encode( original, 0, "Demo.assets", DateTimeOffset.UnixEpoch ) )!;
        var undo = root["history"]!["scenes"]![original.Document.ActiveScene.Value.ToString( "D" )]!["undo"]!.AsArray( );
        if ( mutation == "version" )
        {
            undo[1]!["changes"]![0]!["before"] = new string( '0', 64 );
        }
        else if ( mutation == "index" )
        {
            undo[0]!["changes"]![0]!["index"] = 999;
        }
        else
        {
            undo[1]!["changes"]![0]!["op"] = "unknown";
        }

        var loaded = SessionCodec.Decode( System.Text.Encoding.UTF8.GetBytes( root.ToJsonString( ) ) );
        Assert.True( loaded.Success );
        Assert.True( SceneEquality.Equivalent( original.Document.Scenes[0], loaded.Value!.Session.Document.Scenes[0], Kinds ) );
        Assert.Equal( mutation == "index" ? 2 : 1, loaded.Value.Session.Histories[original.Document.ActiveScene].Undo.Length );
        Assert.NotEmpty( loaded.HistoryWarnings );
    }

    /// <summary>A step's time and marks live in the file, and survive undo in the redo stack as well.</summary>
    [Fact]
    public void StepTimesAndMarksSurviveRestart( )
    {
        var session = Drawing( 1 );
        var id = session.Document.ActiveScene;
        var made = DateTimeOffset.FromUnixTimeMilliseconds( 1_790_000_000_000 );
        var history = session.Histories[id];
        var timed = history.Undo.SetItem( 0, history.Undo[0] with { At = made, MarksStart = true } );
        session = session with { Histories = session.Histories.SetItem( id, history with { Undo = timed } ) };
        session = ReplayMarks.SetEnd( session, id );

        var restored = SessionCodec.Decode( SessionCodec.Encode( session, 0, "Demo.assets", DateTimeOffset.UnixEpoch ) ).Value!.Session;

        var steps = restored.Histories[id].Undo;
        Assert.Equal( made, steps[0].At );
        Assert.True( steps[0].MarksStart );
        Assert.True( steps[1].MarksEnd );
        Assert.Null( steps[1].At );
    }

    /// <summary>A step with no time or mark reads and writes as steps always did, so sessions without them do not change.</summary>
    [Fact]
    public void AStepWithNoTimeOrMarkWritesNoNewFields( )
    {
        var session = Drawing( 1 );
        var root = JsonNode.Parse( SessionCodec.Encode( session, 0, "Demo.assets", DateTimeOffset.UnixEpoch ) )!;
        var step = root["history"]!["scenes"]![session.Document.ActiveScene.Value.ToString( "D" )]!["undo"]![0]!.AsObject( );

        Assert.Equal( ["label", "changes"], step.Select( member => member.Key ) );
    }

    /// <summary>A time no date can hold costs that step its time, not the history behind it.</summary>
    [Fact]
    public void ATimeOutOfRangeReadsAsNoTime( )
    {
        var session = Drawing( 1 );
        var id = session.Document.ActiveScene;
        var root = JsonNode.Parse( SessionCodec.Encode( session, 0, "Demo.assets", DateTimeOffset.UnixEpoch ) )!;
        root["history"]!["scenes"]![id.Value.ToString( "D" )]!["undo"]![0]!["at"] = long.MaxValue;

        var loaded = SessionCodec.Decode( System.Text.Encoding.UTF8.GetBytes( root.ToJsonString( ) ) );

        Assert.Empty( loaded.HistoryWarnings );
        Assert.Equal( 2, loaded.Value!.Session.Histories[id].Undo.Length );
        Assert.Null( loaded.Value.Session.Histories[id].Undo[0].At );
    }

    [Fact]
    public void RemovedObjectsMetadataCountersAndRedoSurviveRestart( )
    {
        var (session, picture) = Session
            .Create( )
            .WithPicture( );

        var id = session.Document.ActiveScene;
        var start = session.Document.Scenes[0];
        var placed = SceneEdits.PlaceCallout( start, default, session.Tools.StyleFor( Tool.Callout ) ).Value;

        session = HistoryEdits.Commit( session, id, placed, "Place", Kinds ).Value;

        session = HistoryEdits.Commit( session, id, SceneEdits.Remove( placed, [placed.Shapes[0].Id] )
                    .Value with
        {
            Background = picture
        }, "Remove", Kinds ).Value;

        session = HistoryEdits.Undo( session, id, Kinds ).Value;

        var restored = SessionCodec.Decode( SessionCodec.Encode( session, 0, "Demo.assets", DateTimeOffset.UnixEpoch ) ).Value!.Session;

        Assert.Single( restored.Histories[id].Redo );
        Assert.Equal( 2, restored.Document.Scenes[0].NextCallout );
        restored = HistoryEdits.Redo( restored, id, Kinds ).Value;

        Assert.Empty( restored.Document.Scenes[0].Shapes );
        Assert.Equal( picture, restored.Document.Scenes[0].Background );
        restored = HistoryEdits.Undo( restored, id, Kinds ).Value;

        Assert.True( SceneEquality.Equivalent( placed, restored.Document.Scenes[0], Kinds ) );
        restored = HistoryEdits.Undo( restored, id, Kinds ).Value;

        Assert.True( SceneEquality.Equivalent( start, restored.Document.Scenes[0], Kinds ) );
    }

    [Fact]
    public void GlobalSixteenMiBBudgetTruncatesOldestStepsAndDropsUnreachablePoolEntries( )
    {
        var session = Session.Create( );
        var scenes = ImmutableArray.CreateBuilder<Scene>( );
        var histories = session
            .Histories.Clear( )
            .ToBuilder( );

        for ( var sceneNumber = 0; sceneNumber < 100; sceneNumber++ )
        {
            var scene = Scene.Create( "Scene " + sceneNumber );
            var steps = ImmutableArray.CreateBuilder<HistoryStep>( );
            var id = ShapeId.New( );
            for ( var step = 0; step < 50; step++ )
            {
                var prefix = sceneNumber + ":" + step + ";";
                var text = prefix + new string( 'x', 10000 - prefix.Length );
                var next = scene with
                {
                    Shapes =
                    [
                        new TextShape
                        {
                            Id = id,
                            Style = session.Tools.StyleFor( Tool.Text ),
                            Placement = default,
                            Text = text,
                            TextStyle = session.Tools.Text
                        }
                    ]
                };

                steps.Add( new( "Edit", scene, next ) );
                scene = next;
            }

            scenes.Add( scene );
            histories[scene.Id] = new( steps.ToImmutable( ), [] );
        }

        session = (session with { Histories = histories.ToImmutable( ) }).WithPages( scenes.ToImmutable( ), scenes[0].Id );
        var bytes = SessionCodec.Encode( session, 0, "Demo.assets", DateTimeOffset.UnixEpoch );
        var root = JsonNode.Parse( bytes )!;
        var versions = root["history"]!["shapePool"]!.AsObject( );
        var geometryKeys = versions
            .Select( pair => pair.Value!["geometry"]!.GetValue<string>( ) )
            .ToHashSet( );

        var pooledBytes = versions.Sum( pair => ( long ) Encoding.UTF8.GetByteCount( pair.Value!.ToJsonString( ) ) ) +
                          geometryKeys.Sum( key => ( long ) Encoding.UTF8.GetByteCount( root["geometryPool"]![key]!.ToJsonString( ) ) );

        Assert.InRange( pooledBytes, 1, 16 * 1024 * 1024 );
        var loaded = SessionCodec.Decode( bytes );
        Assert.True( loaded.Success );
        Assert.Empty( loaded.HistoryWarnings );
        Assert.All( scenes,
            scene => Assert.True( SceneEquality.Equivalent( scene, loaded.Value!.Session.Document.Scenes.First( value => value.Id == scene.Id ), Kinds ) ) );

        Assert.All( loaded.Value!.Session.Histories.Values, history => Assert.InRange( history.Undo.Length, 1, 49 ) );
    }

    [Fact]
    public void UnknownHistoricalGeometryDoesNotPreventLoadingAnEmptyCurrentScene( )
    {
        var session = Drawing( 0 );
        var scene = session.Document.Scenes[0];
        session = HistoryEdits.Commit( session, scene.Id, SceneEdits.Remove( scene, [scene.Shapes[0].Id] )
                .Value, "Remove", Kinds ).Value;

        var root = JsonNode.Parse( SessionCodec.Encode( session, 0, "Demo.assets", DateTimeOffset.UnixEpoch ) )!;
        root["geometryPool"]!
            .AsObject( )
            .First( )
            .Value!["type"] = "unknown";

        var loaded = SessionCodec.Decode( Encoding.UTF8.GetBytes( root.ToJsonString( ) ) );
        Assert.True( loaded.Success );
        Assert.Empty( loaded.Value!.Session.Document.Scenes[0].Shapes );
        Assert.Empty( loaded.Value.Session.Histories[scene.Id].Undo );
        Assert.NotEmpty( loaded.HistoryWarnings );
    }
}
