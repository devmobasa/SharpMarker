using System.Text.Json;
using System.Text.Json.Serialization;
using SharpMarker.Config;
using SharpMarker.Domain;
using ConfigTokens = global::SharpMarker.Config;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Services.Wire;

// Schema 2: boards, each with its pages. Schema 3 is schema 2 with the canvas anchor and the pages views keep, written only for a
// session that has been shown across several monitors, so every other session stays readable by builds that read schema 2.

public sealed record SessionV2Dto(
    string Kind,
    int SchemaVersion,
    long Revision,
    DateTimeOffset SavedAtUtc,
    InfoDto Info,
    string AssetsDir,
    Dictionary<string, JsonElement> GeometryPool,
    DocumentV2Dto Document,
    JsonElement History,
    ToolsDto Tools,
    string[] RecentColors,
    Dictionary<Guid, PointDto> PageOffsets,
    [property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    PointDto? CanvasAnchor = null,
    [property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    Dictionary<string, Guid>? ViewPages = null );

public sealed record DocumentV2Dto(
    Guid ActiveScene,
    BoardV2Dto[] Boards,
    PageV2Dto[] Scenes,
    DeletedPageV2Dto[] DeletedScenes,
    DeletedBoardV2Dto[] DeletedBoards,
    AssetDto[] Assets );

/// <summary>A board: its slug, name and look, the page it opens on (none while it has no pages), its pen, and how it is kept.</summary>
public sealed record BoardV2Dto( string Id, string Name, BoardLookV2Dto Look, Guid? ActivePage, BoardPenV2Dto Pen, bool Pinned, bool Persist );

/// <summary>A board's look: its colour, none for the live desktop, and its paper, plain when left out.</summary>
public sealed record BoardLookV2Dto( string? Color, PaperV2Dto? Paper = null );

public sealed record PaperV2Dto(
    [property: JsonConverter( typeof( KebabCaseEnumConverter<PaperKind> ) )]
    PaperKind Kind,
    int Spacing );

/// <summary>The pen a board starts with: a fixed colour, a colour that contrasts with the board, or neither to keep the user's.</summary>
public sealed record BoardPenV2Dto( string? Color, bool AutoContrast );

public sealed record PageV2Dto( Guid Id, string Board, string Name, PageBackgroundV2Dto Background, ShapeDto[] Shapes, int NextCallout, int NextArrowLabel );

public sealed record DeletedPageV2Dto( PageV2Dto Scene, int OriginalIndex, DateTimeOffset DeletedUtc );

/// <summary>A deleted board with its pages in order, restorable with them.</summary>
public sealed record DeletedBoardV2Dto( BoardV2Dto Board, int OriginalIndex, PageV2Dto[] Pages, DateTimeOffset DeletedUtc );

/// <summary>
/// A page's own background. It normally shows its board (<c>inherit</c>); a picture page shows an image. A transparent or coloured
/// override comes only from sessions saved before boards, until the page is set back to its board's look.
/// </summary>
[JsonPolymorphic( TypeDiscriminatorPropertyName = "type" )]
[JsonDerivedType( typeof( InheritV2Dto ), LocalNames.Inherit )]
[JsonDerivedType( typeof( TransparentV2Dto ), DrawingKindNames.Transparent )]
[JsonDerivedType( typeof( ColorV2Dto ), DrawingKindNames.Board )]
[JsonDerivedType( typeof( PictureV2Dto ), DomainTokens.DrawingKindNames.Image )]
public abstract record PageBackgroundV2Dto;

public sealed record InheritV2Dto : PageBackgroundV2Dto;

public sealed record TransparentV2Dto : PageBackgroundV2Dto;

public sealed record ColorV2Dto( string Color ) : PageBackgroundV2Dto;

/// <summary>A picture page: the image, its fit and frame, and the colour under it, none to show the board's.</summary>
public sealed record PictureV2Dto( string Asset, ImageFit Fit, string? Underlay, RectDto Frame ) : PageBackgroundV2Dto;

/// <summary>A page's name, board, background and counters in a history step.</summary>
public sealed record PageMetadataV2Dto( Guid Id, string Board, string Name, PageBackgroundV2Dto Background, int NextCallout, int NextArrowLabel );

/// <summary>
/// An enum as its kebab-case name, read exactly: no other spelling and no number is accepted. Schema 2 writes its own enums this way;
/// those its shapes, tools and images use keep their own names.
/// </summary>
public sealed class KebabCaseEnumConverter<T> : JsonConverter<T> where T : struct, Enum
{
    private static readonly Dictionary<T, string> Names = Enum
        .GetValues<T>( )
        .ToDictionary( value => value, value => JsonNamingPolicy.KebabCaseLower.ConvertName( value.ToString( ) ) );

    private static readonly Dictionary<string, T> Values = Names.ToDictionary( pair => pair.Value, pair => pair.Key, StringComparer.Ordinal );

    public override T Read( ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options )
    {
        if ( reader.TokenType != JsonTokenType.String || !Values.TryGetValue( reader.GetString( )!, out var value ) )
        {
            throw new JsonException( "Unknown " + typeof( T ).Name + ConfigTokens.StorageNames.CurrentDirectory );
        }

        return value;
    }

    public override void Write( Utf8JsonWriter writer, T value, JsonSerializerOptions options ) =>
        writer.WriteStringValue( Names.TryGetValue( value, out var name )
            ? name
            : throw new JsonException( "Unknown " + typeof( T ).Name + ConfigTokens.StorageNames.CurrentDirectory ) );
}

file static class LocalNames
{
    internal const string Inherit = "inherit";
}
