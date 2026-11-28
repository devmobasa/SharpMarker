using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class PixelEraserPersistenceTests
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    [Fact]
    public void ErasedPiecesAndTheirSingleUndoStepSurviveRestartWhileTheEraserModeIsNotSaved( )
    {
        var original = Session.Create( );
        var stroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 100, 200 ), 0.3f ),
            Style = original.Tools.StyleFor( Tool.Highlighter ),
            Points =
            [
                .. Enumerable
                    .Range( 0, 21 )
                    .Select( index => new Point2( index * 20, index % 3 ) )
            ],
            Pressure =
            [
                .. Enumerable
                    .Range( 0, 21 )
                    .Select( index => index / 20f )
            ],
            Kind = StrokeKind.Highlighter
        };

        var box = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 280, 180 ), 0 ),
            Style = original.Tools.StyleFor( Tool.Rectangle ),
            Size = new( 40, 80 )
        };

        var start = original with { Document = original.Document with { Scenes = [original.Document.Scenes[0] with { Shapes = [stroke, box] }] } };
        var s = Scenario
            .Start( session: start )
            .Command( CommandNames.EraserModePixel )
            .Command( CommandNames.SetDrawingThickness, 20f );

        s
            .Press( 300, 150 )
            .Move( 302, 260 )
            .Move( 300, 330 )
            .Release( );

        var erased = s.Scene;
        Assert.Equal( 1, s.UndoCount );
        Assert.Equal( 3, erased.Shapes.Length );
        Assert.Same( box, erased.Shapes[^1] );

        var bytes = SessionCodec.Encode( s.Session, 1, "Demo.assets", DateTimeOffset.UnixEpoch );
        var restored = SessionCodec.Decode( bytes );

        Assert.True( restored.Success );
        var session = restored.Value!.Session;
        var scene = session.Document.Scenes[0];
        Assert.True( SceneEquality.Equivalent( erased, scene, Kinds ) );
        var pieces = scene
            .Shapes.Take( 2 )
            .Cast<StrokeShape>( )
            .ToArray( );

        Assert.Equal( stroke.Id, pieces[0].Id );
        Assert.All( pieces, piece => Assert.Equal( piece.Points.Length, piece.Pressure!.Value.Length ) );
        Assert.Equal( 20, session.Tools.StyleFor( Tool.Eraser )
            .Width );

        Assert.Equal( EraserMode.Object, Scenario.Start( session: session )
            .App.State.EraserMode );

        var tools = JsonNode.Parse( bytes )!["tools"]!
            .AsObject( )
            .Select( pair => pair.Key )
            .Order( );

        var baseline = JsonNode.Parse( SessionCodec.Encode( start, 1, "Demo.assets", DateTimeOffset.UnixEpoch ) )!["tools"]!
            .AsObject( )
            .Select( pair => pair.Key )
            .Order( );

        Assert.Equal( baseline, tools );

        var undone = HistoryEdits.Undo( session, scene.Id, Kinds ).Value;

        Assert.True( SceneEquality.Equivalent( start.Document.Scenes[0], undone.Document.Scenes[0], Kinds ) );
        var redone = HistoryEdits.Redo( undone, scene.Id, Kinds ).Value;

        Assert.True( SceneEquality.Equivalent( erased, redone.Document.Scenes[0], Kinds ) );
    }
}
