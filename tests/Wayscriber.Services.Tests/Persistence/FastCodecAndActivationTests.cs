using System.Collections.Immutable;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Services.Persistence;
using Wayscriber.Services.Wire;
using Wayscriber.TestSupport;

namespace Wayscriber.Services.Tests;

public sealed class FastCodecAndActivationTests : IDisposable
{
    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    private readonly string _root = ResolvedFolder.Create( "sm-fast-codec-" );

    [Fact]
    public void EncodeMatchesLegacySessionV2DtoSerializationByteForByte( )
    {
        var session = RichSession( );
        var savedAt = new DateTimeOffset( 2026, 4, 15, 10, 20, 30, 456, TimeSpan.FromHours( 2 ) );
        var assetsDir = "Demo.assets";

        var encoded = SessionCodec.Encode( session, 7, assetsDir, savedAt );
        var expected = LegacyEncode( session, 7, assetsDir, savedAt );

        Assert.Equal( Encoding.UTF8.GetString( expected ), Encoding.UTF8.GetString( encoded ) );
        Assert.Equal( expected, encoded );
    }

    [Fact]
    public void EncodePlainSchemaTwoSessionMatchesLegacyDtoByteForByte( )
    {
        var session = Session.Create( "Plain" ) with { RecentColors = [new Rgba( 0, 0, 0 ), new Rgba( 255, 0, 0 )] };
        var savedAt = DateTimeOffset.UnixEpoch;
        var assetsDir = "Plain.assets";

        var encoded = SessionCodec.Encode( session, 1, assetsDir, savedAt );
        var expected = LegacyEncode( session, 1, assetsDir, savedAt );

        Assert.Equal( expected, encoded );
    }

    [Fact]
    public void DecodeMemoizesHistoryVersionsAndPreservesInvalidEntryWarnings( )
    {
        var session = Session.Create( "Memo" );
        var sceneId = session.Document.ActiveScene;
        var baseStroke = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Style = session.Tools.StyleFor( Tool.Pen ),
            Points = [new( 0, 0 ), new( 10, 10 )]
        };

        session = HistoryEdits.Commit( session, sceneId, session.Document.Scenes[0] with { Shapes = [baseStroke] }, "Draw", Kinds ).Value;
        for ( var i = 0; i < 3; i++ )
        {
            var restyled = SceneEdits.Restyle( session.Document.Scenes[0], [baseStroke.Id], baseStroke.Style with { Width = 10 + i } ).Value;
            session = HistoryEdits.Commit( session, sceneId, restyled, "Style", Kinds ).Value;
        }

        var root = JsonNode.Parse( SessionCodec.Encode( session, 0, "Memo.assets", DateTimeOffset.UnixEpoch ) )!;
        var pool = root["history"]!["shapePool"]!.AsObject( );
        var undo = root["history"]!["scenes"]![sceneId.Value.ToString( "D" )]!["undo"]!.AsArray( );
        var oldestHash = undo[0]!["changes"]![0]!["after"]!.GetValue<string>( );
        pool[oldestHash]!["placement"]!["x"] = 999.0;
        pool[new string( '0', 64 )] = JsonNode.Parse( """{"type":"invalid"}""" );

        var decoded = SessionCodec.Decode( Encoding.UTF8.GetBytes( root.ToJsonString( ) ) );

        Assert.True( decoded.Success, decoded.Error?.ToString( ) );
        var warningText = string.Join( "; ", decoded.HistoryWarnings.Select( w => $"{w.Scene}:{w.Reason}" ) );
        Assert.True( decoded.Value!.Session.Histories[sceneId].Undo.Length == 2,
            $"Expected 2 undo steps, got {decoded.Value.Session.Histories[sceneId].Undo.Length}. Warnings: {warningText}" );
        Assert.Equal( 1, decoded.HistoryWarnings.Count( warning => warning.Reason == "History truncated at invalid step" ) );
        Assert.Equal( 2, decoded.HistoryWarnings.Count( warning => warning.Reason == "Invalid history pool entry" ) );
    }

    [Fact]
    public void ReadVerifiedRetainsSharedAssetsAndRefusesDamagedUnchosenRoot( )
    {
        var path = Path.Combine( _root, "Shared.wayscriber" );
        var (firstSession, firstAsset, firstBytes) = SessionStoreTests.ImageSession( );
        var extraPng = ScenePngBuilder.Padded( 128, 77 );
        var extraId = new AssetId( Convert.ToHexStringLower( SHA256.HashData( extraPng ) ) );
        var secondShape = new ImageShape
        {
            Id = ShapeId.New( ),
            Style = firstSession.Tools.StyleFor( Tool.Image ),
            Placement = default,
            Asset = extraId,
            Size = new( 2, 2 )
        };

        var secondScene = firstSession.Document.Scenes[0] with { Shapes = [.. firstSession.Document.Scenes[0].Shapes, secondShape] };
        var secondSession = firstSession with
        {
            Document = firstSession.Document with
            {
                Scenes = firstSession.Document.Scenes.SetItem( 0, secondScene ),
                Assets = firstSession.Document.Assets.Add( extraId, new( extraId, "image/png", 1, 1, extraPng.Length ) )
            }
        };

        using ( var store = new SessionStore( path ) )
        {
            var firstSave = store.Save( firstSession, 0, new Dictionary<AssetId, byte[]> { [firstAsset] = firstBytes } );
            using var first = firstSave.Value;
            Assert.True( firstSave.Success, firstSave.Error?.ToString( ) );
            var secondSave = store.Save( secondSession, first!.Revision,
                new Dictionary<AssetId, byte[]> { [firstAsset] = firstBytes, [extraId] = extraPng } );
            using var second = secondSave.Value;
            Assert.True( secondSave.Success, secondSave.Error?.ToString( ) );
        }

        using var reader = new SessionStore( path );
        var verified = reader.ReadVerified( );
        using var owner = verified.Value;

        Assert.True( verified.Success, verified.Error?.ToString( ) );
        Assert.Equal( 2, verified.Value!.Revision );
        Assert.Empty( verified.HistoryWarnings );
        Assert.Equal( new HashSet<AssetId> { firstAsset, extraId }, verified.Value.RetainedAssets.Keys.ToHashSet( ) );

        File.WriteAllText( Path.Combine( _root, "Shared.assets", firstAsset.Sha256Hex ), "tampered" );
        var refused = reader.ReadVerified( );
        Assert.False( refused.Success );
        Assert.Equal( LoadError.MissingAsset, refused.Error );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );

    private static Session RichSession( )
    {
        var session = Session.Create( "Rich" );
        var firstPage = session.Document.Scenes[0];
        var strokeA = new StrokeShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 10, 20 ), 0.5f ),
            Style = session.Tools.StyleFor( Tool.Pen ),
            Points = [new( 0, 0 ), new( 12.5f, 25 )]
        };

        // Second shape shares identical geometry with strokeA to exercise pool deduplication.
        var strokeB = strokeA with { Id = ShapeId.New( ), Placement = new( new( 30, 40 ), 0 ) };
        var rect = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 5, 15 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Rectangle ),
            Size = new( 80, 40 ),
            CornerRadius = 6
        };

        session = HistoryEdits.Commit( session, firstPage.Id, firstPage with { Shapes = [strokeA, strokeB] }, "Draw strokes", Kinds ).Value;
        session = HistoryEdits.Commit( session, firstPage.Id, session.Document.Scenes[0] with { Shapes = [strokeA, strokeB, rect] }, "Add rect", Kinds ).Value;
        session = HistoryEdits.Undo( session, firstPage.Id, Kinds ).Value;
        session = DocumentEdits.Create( session ).Value;

        var secondPage = session.Document.ActiveScene;

        return session with
        {
            RecentColors = [new Rgba( 255, 0, 0 ), new Rgba( 0, 0, 255 )],
            PageOffsets = ImmutableDictionary<SceneId, Vector2>.Empty.Add( firstPage.Id, new( 100, -50 ) ),
            CanvasAnchor = new Point2( 12, 34 ),
            ViewPages = ImmutableDictionary<string, SceneId>.Empty.Add( "DP-1", secondPage )
        };
    }

    private static byte[] LegacyEncode( Session session, long revision, string assetsDir, DateTimeOffset savedAtUtc )
    {
        var pool = new Dictionary<string, GeometryDto>( StringComparer.Ordinal );
        var geometryBytes = new Dictionary<string, byte[]>( StringComparer.Ordinal );
        var geometryKeys = new Dictionary<GeometryDto, string>( );

        ShapeDto Pack( Shape shape )
        {
            var geometry = ShapeWire.Geometry( shape );
            if ( geometryKeys.TryGetValue( geometry, out var key ) )
            {
                return ShapeWire.Pack( shape, key );
            }

            var bytes = WireHash.GeometryBytes( geometry );
            var hash = WireHash.Of( bytes );
            geometryKeys.Add( geometry, hash );
            pool.TryAdd( hash, geometry );
            geometryBytes.TryAdd( hash, bytes );

            return ShapeWire.Pack( shape, hash );
        }

        PageV2Dto Page( Scene page ) => new( page.Id.Value, page.Board.Value, page.Name, SessionCodec.Background( page.Background ), page
            .Shapes.Select( Pack )
            .ToArray( ), page.NextCallout, page.NextArrowLabel );

        var assets = session.Document.Assets.Values
            .OrderBy( asset => asset.Id.Sha256Hex, StringComparer.Ordinal )
            .Select( asset => new AssetDto( asset.Id.Sha256Hex, asset.MediaType, asset.Width, asset.Height, asset.Bytes ) )
            .ToArray( );

        BoardV2Dto Board( Board board ) => new( board.Id.Value, board.Name,
            new( board.Look.Color?.ToHex( ), new( board.Look.Paper.Kind, board.Look.Paper.Spacing ) ), board.ActivePage?.Value,
            new( board.Pen.Color?.ToHex( ), board.Pen.AutoContrast ), board.Pinned, board.Persist );

        var document = new DocumentV2Dto( session.Document.ActiveScene.Value,
            [.. session.Document.Boards.Select( Board )],
            [.. session.Document.Scenes.Select( Page )],
            [.. session.Document.DeletedScenes.Select( deleted => new DeletedPageV2Dto( Page( deleted.Scene ), deleted.OriginalIndex, deleted.DeletedUtc ) )],
            [
                .. session.Document.DeletedBoards.Select( deleted =>
                    new DeletedBoardV2Dto( Board( deleted.Board ), deleted.OriginalIndex, [.. deleted.Pages.Select( Page )], deleted.DeletedUtc ) )
            ],
            assets );

        var currentGeometry = pool.Keys.ToHashSet( StringComparer.Ordinal );
        var captured = HistoryCodec.Capture( session, Pack, geometryBytes, HistoryCodec.MaxSteps );
        currentGeometry.UnionWith( captured.ReferencedGeometry );
        var geometry = pool
            .Where( pair => currentGeometry.Contains( pair.Key ) )
            .ToDictionary( pair => pair.Key, pair => JsonSerializer.SerializeToElement( pair.Value, SessionJson.Default.GeometryDto ) );

        var historyDto = new HistoryDto(
            captured.ShapePool.ToDictionary( pair => pair.Key,
                pair => JsonSerializer.SerializeToElement( JsonSerializer.Deserialize( pair.Value, SessionJson.Default.ShapeDto )!,
                    SessionJson.Default.ShapeDto ) ),
            captured.Scenes.ToDictionary( pair => pair.Key, pair => new HistorySceneDto(
                pair.Value.Undo.Select( step => JsonSerializer.SerializeToElement( step, SessionJson.Default.StepDto ) ).ToArray( ),
                pair.Value.Redo.Select( step => JsonSerializer.SerializeToElement( step, SessionJson.Default.StepDto ) ).ToArray( ) ) ) );

        var stamp = ToolSettings.Create( ).StyleFor( Tool.Stamp );
        var styles = session.Tools.Styles
            .Where( pair => pair.Key != Tool.Stamp || pair.Value != stamp )
            .ToDictionary( pair => pair.Key, pair => ShapeWire.Style( pair.Value ) );

        var tools = new ToolsDto( session.Tools.CurrentTool, session.Tools.MinThickness, session.Tools.MaxThickness, session.Tools.SmoothingPasses,
            styles, ShapeWire.TextStyle( session.Tools.Text ), session.Tools.Polygon, session.Tools.LastFill?.ToHex( ), session.Tools.Arrow,
            Redaction: session.Tools.Redaction,
            StampGlyph: session.Tools.StampGlyph == StampGlyph.Check ? null : StampChoices.Value( session.Tools.StampGlyph ),
            StampSize: session.Tools.StampSize == StampLimits.DefaultSize ? null : session.Tools.StampSize );

        var offsets = session.PageOffsets.ToDictionary( pair => pair.Key.Value, pair => new PointDto( pair.Value.X, pair.Value.Y ) );
        var anchor = session.CanvasAnchor is { } point ? new PointDto( point.X, point.Y ) : null;
        var views = session.ViewPages.IsEmpty ? null : session.ViewPages.ToDictionary( pair => pair.Key, pair => pair.Value.Value, StringComparer.Ordinal );
        var schema = anchor is null && views is null ? 2 : SessionCodec.AnchoredSchema;
        var info = new InfoDto( session.Info.Id, session.Info.Name, session.Info.CreatedUtc );
        var dto = new SessionV2Dto( StorageNames.WayscriberSession, schema, revision, savedAtUtc, info, assetsDir, geometry, document,
            JsonSerializer.SerializeToElement( historyDto, SessionJson.Default.HistoryDto ), tools,
            session.RecentColors.Select( color => color.ToHex( ) ).ToArray( ), offsets, anchor, views );

        return JsonSerializer.SerializeToUtf8Bytes( dto, SessionJson.Default.SessionV2Dto );
    }
}
