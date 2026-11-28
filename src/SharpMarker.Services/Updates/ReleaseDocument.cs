using System.Text.Json.Serialization;

namespace SharpMarker.Services.Updates;

/// <summary>The GitHub release and static manifest wire shapes. Unknown fields, including assets, are ignored.</summary>
internal sealed record ReleaseDocument
{
    [JsonPropertyName( "tag_name" )]
    public string? Tag { get; init; }

    [JsonPropertyName( "html_url" )]
    public string? HtmlUrl { get; init; }

    [JsonPropertyName( "name" )]
    public string? Name { get; init; }

    [JsonPropertyName( "published_at" )]
    public string? PublishedAt { get; init; }

    [JsonPropertyName( "draft" )]
    public bool Draft { get; init; }

    [JsonPropertyName( "prerelease" )]
    public bool PreRelease { get; init; }

    [JsonPropertyName( "version" )]
    public string? Version { get; init; }

    [JsonPropertyName( "released" )]
    public string? Released { get; init; }

    [JsonPropertyName( "notes_url" )]
    public string? NotesUrl { get; init; }
}

[JsonSerializable( typeof( ReleaseDocument ) )]
internal sealed partial class ReleaseJson : JsonSerializerContext;
