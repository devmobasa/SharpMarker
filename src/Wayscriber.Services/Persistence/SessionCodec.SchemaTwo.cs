using System.Buffers;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Services.Wire;

namespace Wayscriber.Services.Persistence;

public static partial class SessionCodec
{
    private static readonly JsonTypeInfo<DocumentV2Dto> DocumentType =
        ( JsonTypeInfo<DocumentV2Dto> ) SessionJson.Default.GetTypeInfo( typeof( DocumentV2Dto ) )!;

    private static readonly JsonTypeInfo<ToolsDto> ToolsType =
        ( JsonTypeInfo<ToolsDto> ) SessionJson.Default.GetTypeInfo( typeof( ToolsDto ) )!;

    private static byte[] WriteEncodedSession( Session session, int schema, long revision, DateTimeOffset savedAtUtc, InfoDto info, string assetsDir,
        Dictionary<string, byte[]> geometryBytes, HashSet<string> currentGeometry, DocumentV2Dto document, HistoryCodec.CapturedHistory history )
    {
        var buffer = new ArrayBufferWriter<byte>( );
        using ( var writer = new Utf8JsonWriter( buffer ) )
        {
            writer.WriteStartObject( );
            writer.WriteString( "kind", StorageNames.WayscriberSession );
            writer.WriteNumber( "schemaVersion", schema );
            writer.WriteNumber( "revision", revision );
            writer.WriteString( "savedAtUtc", savedAtUtc );
            writer.WritePropertyName( "info" );
            JsonSerializer.Serialize( writer, info, SessionJson.Default.InfoDto );
            writer.WriteString( "assetsDir", assetsDir );
            WriteRawObject( writer, "geometryPool", geometryBytes, currentGeometry );
            writer.WritePropertyName( "document" );
            JsonSerializer.Serialize( writer, document, DocumentType );
            WriteHistory( writer, history );
            writer.WritePropertyName( "tools" );
            JsonSerializer.Serialize( writer, Tools( session.Tools ), ToolsType );
            WriteSessionExtras( writer, session );
            writer.WriteEndObject( );
        }

        return buffer.WrittenSpan.ToArray( );
    }

    private static void WriteRawObject( Utf8JsonWriter writer, string name, Dictionary<string, byte[]> entries, HashSet<string>? filter = null )
    {
        writer.WritePropertyName( name );
        writer.WriteStartObject( );
        foreach ( var (key, bytes) in entries )
        {
            if ( filter is null || filter.Contains( key ) )
            {
                writer.WritePropertyName( key );
                writer.WriteRawValue( bytes, skipInputValidation: true );
            }
        }

        writer.WriteEndObject( );
    }

    private static void WriteHistory( Utf8JsonWriter writer, HistoryCodec.CapturedHistory history )
    {
        writer.WritePropertyName( "history" );
        writer.WriteStartObject( );
        WriteRawObject( writer, "shapePool", history.ShapePool );
        writer.WritePropertyName( "scenes" );
        writer.WriteStartObject( );
        foreach ( var (sceneId, sceneHistory) in history.Scenes )
        {
            writer.WritePropertyName( sceneId.ToString( "D" ) );
            writer.WriteStartObject( );
            WriteSteps( writer, "undo", sceneHistory.Undo );
            WriteSteps( writer, "redo", sceneHistory.Redo );
            writer.WriteEndObject( );
        }

        writer.WriteEndObject( );
        writer.WriteEndObject( );
    }

    private static void WriteSteps( Utf8JsonWriter writer, string name, StepDto[] steps )
    {
        writer.WritePropertyName( name );
        writer.WriteStartArray( );
        foreach ( var step in steps )
        {
            JsonSerializer.Serialize( writer, step, SessionJson.Default.StepDto );
        }

        writer.WriteEndArray( );
    }

    private static void WriteSessionExtras( Utf8JsonWriter writer, Session session )
    {
        writer.WritePropertyName( "recentColors" );
        writer.WriteStartArray( );
        foreach ( var color in session.RecentColors )
        {
            writer.WriteStringValue( color.ToHex( ) );
        }

        writer.WriteEndArray( );
        writer.WritePropertyName( "pageOffsets" );
        writer.WriteStartObject( );
        foreach ( var (id, point) in session.PageOffsets )
        {
            writer.WritePropertyName( id.Value.ToString( "D" ) );
            writer.WriteStartObject( );
            writer.WriteNumber( "x", point.X );
            writer.WriteNumber( "y", point.Y );
            writer.WriteEndObject( );
        }

        writer.WriteEndObject( );
        if ( session.CanvasAnchor is { } anchor )
        {
            writer.WritePropertyName( "canvasAnchor" );
            writer.WriteStartObject( );
            writer.WriteNumber( "x", anchor.X );
            writer.WriteNumber( "y", anchor.Y );
            writer.WriteEndObject( );
        }

        if ( !session.ViewPages.IsEmpty )
        {
            writer.WritePropertyName( "viewPages" );
            writer.WriteStartObject( );
            foreach ( var (view, page) in session.ViewPages )
            {
                writer.WriteString( view, page.Value.ToString( "D" ) );
            }

            writer.WriteEndObject( );
        }
    }

    /// <summary>
    /// Schema 2: boards with their pages, each page's background as its own, and where each moved page was moved to; schema 3 adds the
    /// canvas anchor.
    /// </summary>
    private static LoadResult DecodeSchemaTwo( ReadOnlySpan<byte> bytes )
    {
        var dto = JsonSerializer.Deserialize( bytes, SessionJson.Default.SessionV2Dto ) ?? throw new JsonException( );
        if ( Envelope( dto.AssetsDir, dto.Revision, dto.Info ) is { } error )
        {
            return new( null, error );
        }

        var shapes = new ShapeReader( dto.GeometryPool );
        var document = Document( Required( dto.Document ), shapes.Unpack );
        var histories = document
            .AllScenes( )
            .ToImmutableDictionary( scene => scene.Id, _ => SceneHistory.Empty );

        var session = new Session( document, histories, Tools( dto.Tools ), dto
            .RecentColors.Select( ShapeWire.Color )
            .ToImmutableArray( ), new( dto.Info.Id, dto.Info.Name, dto.Info.CreatedUtc ) )
        {
            PageOffsets = dto.PageOffsets.ToImmutableDictionary( pair => new SceneId( pair.Key ), pair => new Vector2( Required( pair.Value )
                .X, pair.Value.Y ) ),
            CanvasAnchor = dto.CanvasAnchor is { } anchor ? new Point2( anchor.X, anchor.Y ) : null,
            ViewPages = dto.ViewPages?.ToImmutableDictionary( pair => pair.Key, pair => new SceneId( pair.Value ), StringComparer.Ordinal ) ??
                        ImmutableDictionary<string, SceneId>.Empty
        };

        if ( !DocumentValidator.ValidateSession( session, Kinds )
                .IsEmpty )
        {
            return new( null, LoadError.InvalidDocument );
        }

        var rebuilt = HistoryCodec.Restore( dto.History, session, shapes.UnpackVerified );

        return new( new( rebuilt.Session, dto.Revision, dto.AssetsDir, dto.SavedAtUtc ) ) { HistoryWarnings = shapes.Warnings.AddRange( rebuilt.Warnings ) };
    }

    private static DocumentV2Dto Document( Document document, Func<Shape, ShapeDto> pack )
    {
        PageV2Dto Page( Scene page ) => new( page.Id.Value, page.Board.Value, page.Name, Background( page.Background ), page
            .Shapes.Select( pack )
            .ToArray( ), page.NextCallout, page.NextArrowLabel );

        var assets = document
            .Assets.Values.OrderBy( asset => asset.Id.Sha256Hex, StringComparer.Ordinal )
            .Select( asset => new AssetDto( asset.Id.Sha256Hex, asset.MediaType, asset.Width, asset.Height, asset.Bytes ) );

        return new( document.ActiveScene.Value, [.. document.Boards.Select( Board )], [.. document.Scenes.Select( Page )],
            [.. document.DeletedScenes.Select( deleted => new DeletedPageV2Dto( Page( deleted.Scene ), deleted.OriginalIndex, deleted.DeletedUtc ) )], [
                .. document.DeletedBoards.Select( deleted =>
                    new DeletedBoardV2Dto( Board( deleted.Board ), deleted.OriginalIndex, [.. deleted.Pages.Select( Page )], deleted.DeletedUtc ) )
            ], [.. assets] );
    }

    private static Document Document( DocumentV2Dto dto, Func<ShapeDto, Shape> unpack )
    {
        Scene Page( PageV2Dto page ) => new( new( Required( page )
            .Id ), new( page.Board ), page.Name, Background( Required( page.Background ) ), Required( page.Shapes )
            .Select( unpack )
            .ToImmutableArray( ), page.NextCallout, page.NextArrowLabel );

        var deletedBoards = dto.DeletedBoards.Select( deleted => new DeletedBoard( Board( Required( deleted )
            .Board ), deleted.OriginalIndex, [
            .. Required( deleted.Pages )
                .Select( Page )
        ], deleted.DeletedUtc ) );

        var assets = dto.Assets.Select( asset => new AssetInfo( new( Required( asset )
            .Id ), asset.MediaType, asset.Width, asset.Height, asset.Bytes ) );

        return new( [.. dto.Boards.Select( Board )], [.. dto.Scenes.Select( Page )], new( dto.ActiveScene ), [
            .. dto.DeletedScenes.Select( deleted => new DeletedScene( Page( Required( deleted )
                .Scene ), deleted.OriginalIndex, deleted.DeletedUtc ) )
        ], [.. deletedBoards], assets.ToImmutableDictionary( asset => asset.Id ) );
    }

    private static BoardV2Dto Board( Board board ) => new( board.Id.Value, board.Name,
        new( board.Look.Color?.ToHex( ), new( board.Look.Paper.Kind, board.Look.Paper.Spacing ) ), board.ActivePage?.Value,
        new( board.Pen.Color?.ToHex( ), board.Pen.AutoContrast ), board.Pinned, board.Persist );

    private static Board Board( BoardV2Dto? dto )
    {
        var board = Required( dto );
        var look = Required( board.Look );
        var paper = look.Paper is { } given ? new Paper( given.Kind, given.Spacing ) : Paper.Plain;
        var pen = Required( board.Pen );

        return new( new( board.Id ), board.Name, new( Color( look.Color ), paper ), board.ActivePage is { } page ? new( page ) : null,
            new( Color( pen.Color ), pen.AutoContrast ), board.Pinned, board.Persist );
    }

    private static Rgba? Color( string? hex ) => hex is null ? null : ShapeWire.Color( hex );

    internal static PageBackgroundV2Dto Background( Background value ) => value switch
    {
        InheritBackground => new InheritV2Dto( ),
        ImageBackground { Frame: { } frame } image => new PictureV2Dto( image.Asset.Sha256Hex, image.Fit, image.Underlay?.ToHex( ),
            new( frame.Left, frame.Top, frame.Right, frame.Bottom ) ),
        _ => throw new ArgumentException( "Unknown background." )
    };

    internal static Background Background( PageBackgroundV2Dto value ) => value switch
    {
        InheritV2Dto => new InheritBackground( ),
        PictureV2Dto image => new ImageBackground( new( image.Asset ), image.Fit )
        {
            Underlay = Color( image.Underlay ),
            Frame = new( Required( image.Frame )
                .Left, image.Frame.Top, image.Frame.Right, image.Frame.Bottom )
        },
        _ => throw new JsonException( "Unknown background." )
    };
}
