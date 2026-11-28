using System.Collections.Immutable;
using System.Text.Json.Serialization;

namespace SharpMarker.Config;

public enum RenderProfileExport
{
    [JsonStringEnumMemberName( "off" )] Off,

    [JsonStringEnumMemberName( "active" )] Active,

    [JsonStringEnumMemberName( "profile" )] Profile
}

/// <summary>Exact final-render RGB profiles; null Active keeps the older overlay.colorProfile starting choice.</summary>
public sealed record RenderProfilesConfig
{
    public string? Active { get; init; }

    public bool ApplyToCanvas { get; init; } = true;

    public bool ApplyToUi { get; init; }

    public RenderProfileExport Export { get; init; } = RenderProfileExport.Active;

    public string? ExportProfile { get; init; }

    public ImmutableArray<RenderProfileConfig> Profiles { get; init; } = [];

    public string StartingId( ColorProfile fallback ) => Active ?? RenderProfileNames.Id( fallback );

    public bool Contains( string? id ) => RenderProfileNames.IsBuiltIn( id ) || Profiles.Any( profile => profile.Id == id );

    public RenderProfilesConfig Normalize( )
    {
        var kept = ImmutableArray.CreateBuilder<RenderProfileConfig>( );
        var ids = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var profile in Profiles.IsDefault ? [] : Profiles )
        {
            var normalized = profile.Normalize( );
            if ( normalized.Problem( ) is null && ids.Add( normalized.Id ) )
            {
                kept.Add( normalized );
            }
        }

        var result = this with
        {
            Active = RenderProfileNames.Normalize( Active ),
            ExportProfile = RenderProfileNames.Normalize( ExportProfile ),
            Export = Enum.IsDefined( Export ) ? Export : RenderProfileExport.Active,
            Profiles = ConfigValues.Kept( Profiles, kept.ToImmutable( ) )
        };

        return result with
        {
            Active = result.Active is null || result.Contains( result.Active ) ? result.Active : RenderProfileNames.Normal,
            ExportProfile = result.Contains( result.ExportProfile ) ? result.ExportProfile : null
        };
    }
}

public sealed record RenderProfileConfig
{
    public string Id { get; init; } = "";

    public string Name { get; init; } = "";

    public ImmutableArray<RenderColorMapping> Mappings { get; init; } = [];

    public RenderProfileConfig Normalize( ) => this with
    {
        Id = RenderProfileNames.Normalize( Id ) ?? "",
        Name = Name.Trim( ),
        Mappings = Mappings.IsDefault ? [] : Mappings
    };

    public RenderProfileProblem? Problem( )
    {
        if ( string.IsNullOrWhiteSpace( Id ) || RenderProfileNames.IsBuiltIn( RenderProfileNames.Normalize( Id ) ) )
        {
            return RenderProfileProblem.InvalidId;
        }

        if ( Mappings.Any( IsInvalidMapping ) )
        {
            return RenderProfileProblem.InvalidMapping;
        }

        return null;
    }

    private static bool IsInvalidMapping( RenderColorMapping mapping ) =>
        mapping is null || !RenderProfileNames.TryRgb( mapping.From, out _ ) || !RenderProfileNames.TryRgb( mapping.To, out _ );
}

public sealed record RenderColorMapping

{
    public string From { get; init; } = "";

    public string To { get; init; } = "";
}
