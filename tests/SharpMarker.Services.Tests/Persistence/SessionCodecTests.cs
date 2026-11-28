using System.Collections.Immutable;
using System.Text.Json.Nodes;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed class SessionCodecTests
{
    [Theory]
    [InlineData( "root" )]
    [InlineData( "scene" )]
    [InlineData( "shape" )]
    [InlineData( "tools" )]
    public void ASessionRejectsEvenOptionalAdditiveFieldsInsteadOfSilentlyDroppingThem( string location )
    {
        var bytes = SessionCodec.Encode( Sample( ), 1, "Demo.assets", DateTimeOffset.UnixEpoch );
        var root = JsonNode.Parse( bytes )!;
        var target = location switch
        {
            "scene" => root["document"]!["scenes"]![0]!,
            "shape" => root["document"]!["scenes"]![0]!["shapes"]![0]!,
            "tools" => root["tools"]!,
            _ => root
        };

        target["futureOptionalField"] = null;
        Assert.Equal( LoadError.InvalidJson, SessionCodec.Decode( System.Text.Encoding.UTF8.GetBytes( root.ToJsonString( ) ) )
            .Error );

        root["schemaVersion"] = 4;
        Assert.Equal( LoadError.UnsupportedSchema, SessionCodec.Decode( System.Text.Encoding.UTF8.GetBytes( root.ToJsonString( ) ) )
            .Error );
    }

    [Fact]
    public void SchemaTwoKeepsItsEnvelopeAndShapeDiscriminators( )
    {
        var bytes = SessionCodec.Encode( Sample( 2 ), 1, "Frozen.assets", DateTimeOffset.UnixEpoch );
        var root = JsonNode.Parse( bytes )!.AsObject( );
        Assert.Equal( 2, root["schemaVersion"]!.GetValue<int>( ) );
        Assert.Equal( "wayscriber.session", root["kind"]!.GetValue<string>( ) );
        string[] fields =
        [
            "assetsDir", "document", "geometryPool", "history", "info", "kind", "pageOffsets", "recentColors", "revision",
            "savedAtUtc", "schemaVersion", "tools"
        ];

        Assert.Equal( fields, root
            .Select( pair => pair.Key )
            .Order( ) );

        string[] kinds = ["arrow", "callout", "ellipse", "image", "line", "polygon", "rectangle", "redaction", "stamp", "stroke", "text"];
        var scene = root["document"]!["scenes"]![0]!;
        Assert.Equal( kinds, scene["shapes"]!
            .AsArray( )
            .Select( shape => shape!["type"]!.GetValue<string>( ) )
            .Order( ) );

        Assert.Equal( kinds, root["geometryPool"]!
            .AsObject( )
            .Select( item => item.Value!["type"]!.GetValue<string>( ) )
            .Order( ) );

        Assert.NotNull( scene["background"]!["frame"] );
        Assert.Equal( "image", scene["background"]!["type"]!.GetValue<string>( ) );
        Assert.True( SessionCodec.Decode( bytes )
            .Success );
    }

    [Fact]
    public void ShapePenToolAndBothRecognitionUndoStepsSurviveRestart( )
    {
        var original = Session.Create( );
        var scene = original.Document.Scenes[0];
        var ink = new StrokeShape
        {
            Id = ShapeId.New( ),
            Style = original.Tools.StyleFor( Tool.Pen ),
            Placement = new( new( 100, 200 ), 0 ),
            Points = [new( 0, 0 ), new( 20, 1 ), new( 40, 2 )]
        };

        var drawn = SceneEdits.Add( scene, [ink] ).Value;

        var session = HistoryEdits.Commit( original, scene.Id, drawn, "Draw", Kinds ).Value;

        var line = SharpMarker.Interaction.Tools.ShapeRecognition.ShapeRecognizer.Recognize( ink.Points, ink, 3 )!;
        session = HistoryEdits.Commit( session, scene.Id, SceneEdits.Replace( drawn, [line] )
                .Value, "Recognise shape", Kinds ).Value;

        session = session with { Tools = session.Tools with { CurrentTool = Tool.ShapePen, SmoothingPasses = 6 } };
        var restored = SessionCodec.Decode( SessionCodec.Encode( session, 1, "Demo.assets", DateTimeOffset.UnixEpoch ) );
        Assert.True( restored.Success );
        Assert.Equal( Tool.ShapePen, restored.Value!.Session.Tools.CurrentTool );
        Assert.Equal( 6, restored.Value.Session.Tools.SmoothingPasses );
        var undo = HistoryEdits.Undo( restored.Value.Session, scene.Id, Kinds ).Value;

        var returnedInk = Assert.IsType<StrokeShape>( undo
            .Document.Scenes[0]
            .Shapes[0] );

        Assert.Equal( ink.Id, returnedInk.Id );
        Assert.Equal( ink.Placement, returnedInk.Placement );
        Assert.Equal( ink.Style, returnedInk.Style );
        Assert.Equal( ink.Points.ToArray( ), returnedInk.Points.ToArray( ) );
        Assert.Empty( HistoryEdits
            .Undo( undo, scene.Id, Kinds )
            .Value.Document.Scenes[0].Shapes );
    }

    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    internal static readonly Style Style = new( new Rgba( 10, 20, 30, 40 ), 6, new Rgba( 9, 8, 7 ), 0.5f, LineCap.Square, LineJoin.Bevel );

    internal static Session Sample( int background = 0 )
    {
        var session = Session.Create( );
        var asset = new AssetId( new string( 'a', 64 ) );
        Shape[] shapes =
        [
            new StrokeShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Points = [new( 1, 2 ), new( 3, 4 )],
                Pressure = [0.2f, 0.8f],
                Kind = StrokeKind.Highlighter
            },
            new LineShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Start = new( 1, 2 ),
                End = new( 3, 4 )
            },
            new ArrowShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Start = new( 1, 2 ),
                End = new( 3, 4 ),
                ArrowStyle = ArrowStyle.Curved,
                Heads = ArrowHeads.Both,
                Label = 3,
                Bend = 0.4f,
                LabelSize = 22
            },
            new RectangleShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Size = new( 10, 20 ),
                CornerRadius = 2
            },
            new EllipseShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Size = new( 11, 21 )
            },
            new PolygonShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Vertices = [new( 0, 0 ), new( 10, 0 ), new( 5, 10 )],
                Generator = new( PolygonGeneratorKind.Triangle )
            },
            new CalloutShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Number = 1,
                Radius = 8
            },
            new StampShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Glyph = StampGlyph.Flag,
                Size = 64
            },
            new TextShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Text = "one\ntwo",
                TextStyle = new( "Sans", 21, 500, true, TextAlign.Right, true,
                    new Rgba( 4, 5, 6 ) ),
                WrapWidth = 100
            },
            new ImageShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Asset = asset,
                Size = new( 32, 18 ),
                Crop = new( 10, 20, 110, 120 )
            },
            new RedactionShape
            {
                Id = ShapeId.New( ),
                Placement = default,
                Style = Style,
                Area = new( RedactionAreaKind.Ellipse, new( 10, 10 ) ),
                Mode = RedactionMode.Pixelate,
                Strength = 16
            }
        ];

        var group = GroupId.New( );
        shapes[0] = shapes[0] with { Placement = new( new Point2( -10, 20 ), 0.25f ), Group = group, Locked = true };
        shapes[1] = shapes[1] with { Group = group };
        Background bg = background switch
        {
            1 => new BoardBackground( new Rgba( 1, 2, 3 ) ),
            2 => new ImageBackground( asset, ImageFit.Cover ) { Underlay = new Rgba( 3, 4, 5 ), Frame = new( -10, 20, 200, 140 ) },
            3 => new TransparentBackground( ),
            _ => new InheritBackground( )
        };

        var page = session.Document.Scenes[0] with
        {
            Shapes = shapes.ToImmutableArray( ),
            NextCallout = 2,
            NextArrowLabel = 4,
            Background = bg
        };

        return (session with
        {
            Document = session.Document with
            {
                Assets = ImmutableDictionary<AssetId, AssetInfo>.Empty.Add( asset, new( asset, "image/png", 3840, 2160, 123 ) )
            },
            RecentColors = [new( 7, 8, 9, 10 )],
            Tools = session.Tools with { CurrentTool = Tool.Arrow, SmoothingPasses = 2 }
        }).WithPages( [page] );
    }

    /// <summary>A session saved while Shape Pen was a switch on the Pen opens on the Shape Pen tool; another tool keeps its place.</summary>
    [Theory]
    [InlineData( "Pen", Tool.ShapePen )]
    [InlineData( "Highlighter", Tool.Highlighter )]
    public void TheOldShapePenSwitchOpensOnTheShapePenTool( string current, Tool expected )
    {
        var root = JsonNode.Parse( SessionCodec.Encode( Sample( ), 1, "Demo.assets", DateTimeOffset.UnixEpoch ) )!;
        root["tools"]!["currentTool"] = current;
        root["tools"]!["shapePen"] = true;

        var restored = SessionCodec.Decode( System.Text.Encoding.UTF8.GetBytes( root.ToJsonString( ) ) );

        Assert.Equal( expected, restored.Value!.Session.Tools.CurrentTool );
        Assert.False( JsonNode.Parse( SessionCodec.Encode( restored.Value.Session, 2, "Demo.assets", DateTimeOffset.UnixEpoch ) )!["tools"]!["shapePen"]!
            .GetValue<bool>( ) );
    }

    [Fact]
    public void ArrowDefaultsAndNumberingSurviveTheSessionCodec( )
    {
        var session = Sample( ) with
        {
            Tools = Sample( )
                    .Tools with
            {
                Arrow = new( ArrowStyle.Curved, ArrowHeads.Both, true, -0.7f, 40, 35 )
            }
        };

        var result = SessionCodec.Decode( SessionCodec.Encode( session, 1, "Demo.assets", DateTimeOffset.UnixEpoch ) );
        Assert.True( result.Success );
        Assert.Equal( session.Tools.Arrow, result.Value!.Session.Tools.Arrow );
        Assert.Equal( 4, result.Value.Session.Document.Scenes[0].NextArrowLabel );
        Assert.Equal( 3, Assert.IsType<ArrowShape>( result
                .Value.Session.Document.Scenes[0]
                .Shapes[2] )
            .Label );

        Assert.Equal( 22, Assert.IsType<ArrowShape>( result
                .Value.Session.Document.Scenes[0]
                .Shapes[2] )
            .LabelSize );
    }

    [Fact]
    public void PolygonDefaultsAndTheLastFillSurviveRestartWithoutChangingVertices( )
    {
        var session = Sample( ) with
        {
            Tools = Sample( )
                    .Tools with
            {
                Polygon = new( PolygonGeneratorKind.Regular, 11 ),
                LastFill = new( 20, 80, 200 )
            }
        };

        var result = SessionCodec.Decode( SessionCodec.Encode( session, 1, "Demo.assets", DateTimeOffset.UnixEpoch ) );
        Assert.True( result.Success );
        Assert.Equal( session.Tools.Polygon, result.Value!.Session.Tools.Polygon );
        Assert.Equal( session.Tools.LastFill, result.Value.Session.Tools.LastFill );
        Assert.True( SceneEquality.Equivalent( session.Document.Scenes[0], result.Value.Session.Document.Scenes[0], Kinds ) );
    }

    [Fact]
    public void AnInvalidSavedPolygonDefaultIsRefused( )
    {
        var node = JsonNode.Parse( SessionCodec.Encode( Sample( ), 0, "Demo.assets", DateTimeOffset.UnixEpoch ) )!;
        node["tools"]!["polygon"]!["sides"] = 13;
        Assert.False( SessionCodec.Decode( System.Text.Encoding.UTF8.GetBytes( node.ToJsonString( ) ) )
            .Success );
    }

    [Theory]
    [InlineData( 0 )]
    [InlineData( 1 )]
    [InlineData( 2 )]
    [InlineData( 3 )]
    public void EveryKindAndBackgroundRoundTripsWithFlatPointsAndStrictEnvelope( int background )
    {
        var original = Sample( background );
        var bytes = SessionCodec.Encode( original, 7, "Demo.assets", DateTimeOffset.UnixEpoch );
        var loaded = SessionCodec.Decode( bytes );
        Assert.True( loaded.Success, loaded.Error?.ToString( ) );
        Assert.True( SceneEquality.Equivalent( original.Document.Scenes[0], loaded.Value!.Session.Document.Scenes[0], Kinds ) );
        Assert.Equal( original.Info, loaded.Value.Session.Info );
        Assert.Equal( original.RecentColors.ToArray( ), loaded.Value.Session.RecentColors.ToArray( ) );
        Assert.Equal( Tool.Arrow, loaded.Value.Session.Tools.CurrentTool );
        Assert.Equal( 2, loaded.Value.Session.Tools.SmoothingPasses );
        Assert.Equal( 7, loaded.Value.Revision );
        Assert.Equal( "Demo.assets", loaded.Value.AssetsDir );
        var root = JsonNode.Parse( bytes )!;
        Assert.Equal( "wayscriber.session", root["kind"]!.GetValue<string>( ) );
        Assert.Equal( 2, root["schemaVersion"]!.GetValue<int>( ) );
        var points = root["geometryPool"]!
            .AsObject( )
            .First( item => item.Value!["type"]!.GetValue<string>( ) == "stroke" )
            .Value!["points"]!.AsArray( );

        Assert.Equal( new float[] { 1, 2, 3, 4 }, points.Select( point => point!.GetValue<float>( ) ) );
    }

    [Fact]
    public void ToolSnapshotRestoresDerivedHighlighterWidthRatherThanClampingIt( )
    {
        var original = Session.Create( ) with { Tools = ToolSettings.Create( thickness: 1, minThickness: 1, maxThickness: 1 ) };
        var loaded = SessionCodec.Decode( SessionCodec.Encode( original, 0, "Demo.assets", DateTimeOffset.UnixEpoch ) );
        Assert.True( loaded.Success );
        Assert.Equal( 16, loaded.Value!.Session.Tools.StyleFor( Tool.Highlighter )
            .Width );
    }

    [Theory]
    [InlineData( "schema", LoadError.UnsupportedSchema )]
    [InlineData( "kind", LoadError.WrongKind )]
    [InlineData( "unknown", LoadError.InvalidJson )]
    [InlineData( "null", LoadError.InvalidJson )]
    [InlineData( "path", LoadError.UnsafeAssetsDirectory )]
    [InlineData( "geometry", LoadError.InvalidGeometry )]
    [InlineData( "hash", LoadError.InvalidGeometry )]
    [InlineData( "counter", LoadError.InvalidDocument )]
    [InlineData( "entry", LoadError.InvalidJson )]
    [InlineData( "type", LoadError.InvalidJson )]
    [InlineData( "odd", LoadError.InvalidJson )]
    [InlineData( "style", LoadError.InvalidDocument )]
    public void MalformedInputReturnsTypedError( string mutation, LoadError expected )
    {
        var root = JsonNode.Parse( SessionCodec.Encode( Sample( ), 0, "Demo.assets", DateTimeOffset.UnixEpoch ) )!;
        switch ( mutation )
        {
            case "schema":
                root["schemaVersion"] = 99;

                break;
            case "kind":
                root["kind"] = "legacy.session";

                break;
            case "unknown":
                root["extra"] = true;

                break;
            case "null":
                root["document"] = null;

                break;
            case "path":
                root["assetsDir"] = "../elsewhere";

                break;
            case "geometry":
                root["geometryPool"] = new JsonObject( );

                break;
            case "hash":
                root["geometryPool"]!
                    .AsObject( )
                    .First( )
                    .Value!["points"]![0] = 500;

                break;
            case "counter":
                root["document"]!["scenes"]![0]!["nextCallout"] = 0;

                break;
            case "entry":
                root["document"]!["scenes"]![0]!["shapes"]![0] = null;

                break;
            case "type":
                root["document"]!["scenes"]![0]!["shapes"]![0]!["type"] = "unknown";

                break;
            case "odd":
                root["geometryPool"]!
                    .AsObject( )
                    .First( )
                    .Value!["points"]!
                    .AsArray( )
                    .RemoveAt( 3 );

                break;
            case "style":
                root["document"]!["scenes"]![0]!["shapes"]![0]!["style"]!["opacity"] = 2;

                break;
        }

        var result = SessionCodec.Decode( System.Text.Encoding.UTF8.GetBytes( root.ToJsonString( ) ) );
        Assert.False( result.Success );
        Assert.Equal( expected, result.Error );
        Assert.Null( result.Value );
    }
}
