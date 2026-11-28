using System.Text.Json;
using System.Text.Json.Serialization;

namespace SharpMarker.Services.Wire;

// History is admitted lazily: an invalid historical version must not prevent loading the current drawing.
public sealed record HistoryDto( Dictionary<string, JsonElement> ShapePool, Dictionary<Guid, HistorySceneDto> Scenes );

public sealed record HistorySceneDto( JsonElement[] Undo, JsonElement[] Redo );

/// <summary>A step. <paramref name="At"/> and the marks are left out when they have nothing to say, so a step with neither reads as one always did.</summary>
public sealed record StepDto( string Label, ChangeDto[] Changes,
    [property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    long? At = null,
    [property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    bool? MarksStart = null,
    [property: JsonIgnore( Condition = JsonIgnoreCondition.WhenWritingNull )]
    bool? MarksEnd = null );

[JsonPolymorphic( TypeDiscriminatorPropertyName = "op" )]
[JsonDerivedType( typeof( AddDto ), LocalNames.Add )]
[JsonDerivedType( typeof( RemoveDto ), LocalNames.Remove )]
[JsonDerivedType( typeof( ReplaceDto ), LocalNames.Replace )]
[JsonDerivedType( typeof( OrderDto ), LocalNames.Order )]
[JsonDerivedType( typeof( PageMetadataDto ), LocalNames.Page )]
public abstract record ChangeDto;

public sealed record AddDto( int Index, string After ) : ChangeDto;

public sealed record RemoveDto( int Index, string Before ) : ChangeDto;

public sealed record ReplaceDto( string Before, string After ) : ChangeDto;

public sealed record OrderDto( Guid[] BeforeIds, Guid[] AfterIds ) : ChangeDto;

/// <summary>Schema 2's change to a page's metadata.</summary>
public sealed record PageMetadataDto( PageMetadataV2Dto Before, PageMetadataV2Dto After ) : ChangeDto;

file static class LocalNames
{
    internal const string Add = "add";

    internal const string Order = "order";

    internal const string Page = "page";

    internal const string Remove = "remove";

    internal const string Replace = "replace";
}
