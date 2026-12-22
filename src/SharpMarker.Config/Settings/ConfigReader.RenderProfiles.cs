using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SharpMarker.Config;

internal static partial class ConfigReader
{
    /// <summary>Keep usable neighbours and report invalid or repeated profiles at their original authored positions.</summary>
    private static void ReadProfiles( JsonElement source, JsonObject destination, ImmutableArray<SettingsIssue>.Builder issues )
    {
        var prefix = RenderProfileNames.Section + "." + RenderProfileNames.ProfilesKey;
        if ( source.ValueKind != JsonValueKind.Array )
        {
            issues.Add( new( prefix, SettingsError.InvalidValue ) );

            return;
        }

        var values = new JsonArray( );
        var ids = new HashSet<string>( StringComparer.Ordinal );
        var index = 0;
        foreach ( var element in source.EnumerateArray( ) )
        {
            var key = prefix + "." + index++;
            var fields = ReadProfile( element, key, issues );
            var profile = fields?.Deserialize( ConfigJson.Default.RenderProfileConfig );
            if ( profile is null || profile.Problem( ) is not null )
            {
                issues.Add( new( key, SettingsError.InvalidValue ) );
            }
            else if ( !ids.Add( profile.Normalize( ).Id ) )
            {
                issues.Add( new( key, SettingsError.DuplicateKey ) );
            }
            else
            {
                values.Add( ( JsonNode? ) fields );
            }
        }

        destination[RenderProfileNames.ProfilesKey] = values;
    }

    /// <summary>
    /// A profile's fields read as any other keys are. None when it is not an object, or when its mappings cannot be read: without them it
    /// would be another profile, which a save would then write over the authored one.
    /// </summary>
    private static JsonObject? ReadProfile( JsonElement element, string key, ImmutableArray<SettingsIssue>.Builder issues )
    {
        if ( element.ValueKind != JsonValueKind.Object )
        {
            return null;
        }

        var known = issues.Count;
        var fields = JsonSerializer.SerializeToNode( new RenderProfileConfig( ), ConfigJson.Default.RenderProfileConfig )!.AsObject( );
        Merge( element, fields, ConfigJson.Default.RenderProfileConfig, key + ".", issues, ImmutableArray.CreateBuilder<CommandId>( ) );
        var mappings = new SettingsIssue( key + "." + RenderProfileNames.MappingsKey, SettingsError.InvalidValue );

        return issues.Skip( known ).Contains( mappings ) ? null : fields;
    }

    private static void ValidateRenderProfiles( JsonObject root, ImmutableArray<SettingsIssue>.Builder issues )
    {
        var section = root[RenderProfileNames.Section]!.AsObject( );
        var profiles = section[RenderProfileNames.ProfilesKey]!.Deserialize( ConfigJson.Default.ImmutableArrayRenderProfileConfig );
        var ids = profiles
            .Select( profile => profile.Normalize( ).Id )
            .ToHashSet( StringComparer.Ordinal );
        ValidateProfileId( section, RenderProfileNames.ActiveKey, ids, issues );
        ValidateProfileId( section, RenderProfileNames.ExportProfileKey, ids, issues );
    }

    private static void ValidateProfileId( JsonObject section, string field, HashSet<string> ids, ImmutableArray<SettingsIssue>.Builder issues )
    {
        var id = RenderProfileNames.Normalize( section[field]?.GetValue<string>( ) );
        if ( id is not null && !RenderProfileNames.IsBuiltIn( id ) && !ids.Contains( id ) )
        {
            issues.Add( new( RenderProfileNames.Section + "." + field, SettingsError.InvalidValue ) );
        }
    }
}
