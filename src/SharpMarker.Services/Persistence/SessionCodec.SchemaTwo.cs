using System.Collections.Immutable;
using System.Text.Json;
using SharpMarker.Domain;
using SharpMarker.Services.Wire;

namespace SharpMarker.Services.Persistence;

public static partial class SessionCodec
{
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

        var rebuilt = HistoryCodec.Restore( dto.History, session, shapes.Unpack );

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
        TransparentBackground => new TransparentV2Dto( ),
        BoardBackground board => new ColorV2Dto( board.Color.ToHex( ) ),
        ImageBackground { Frame: { } frame } image => new PictureV2Dto( image.Asset.Sha256Hex, image.Fit, image.Underlay?.ToHex( ),
            new( frame.Left, frame.Top, frame.Right, frame.Bottom ) ),
        _ => throw new ArgumentException( "Unknown background." )
    };

    internal static Background Background( PageBackgroundV2Dto value ) => value switch
    {
        InheritV2Dto => new InheritBackground( ),
        TransparentV2Dto => new TransparentBackground( ),
        ColorV2Dto board => new BoardBackground( ShapeWire.Color( board.Color ) ),
        PictureV2Dto image => new ImageBackground( new( image.Asset ), image.Fit )
        {
            Underlay = Color( image.Underlay ),
            Frame = new( Required( image.Frame )
                .Left, image.Frame.Top, image.Frame.Right, image.Frame.Bottom )
        },
        _ => throw new JsonException( "Unknown background." )
    };
}
