using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization.Metadata;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// The configuration as the JSON the setting rows are built from, whole or one section at a time. Settings turns a configuration into
/// JSON only here, so every refresh reads a section's JSON through the revision's snapshot, which keeps it while the section is unchanged.
/// </summary>
internal static class SettingsJson
{
    /// <summary>The properties the configuration writes; one it never writes, such as the binding order, has no getter.</summary>
    private static readonly FrozenDictionary<string, JsonPropertyInfo> Properties = ConfigJson
        .Default.AppConfig.Properties
        .Where( property => property.Get is not null )
        .ToFrozenDictionary( property => property.Name, StringComparer.Ordinal );

    /// <summary>The configuration's sections, in the order it writes them, without its schema version.</summary>
    internal static ImmutableArray<string> Sections { get; } =
    [
        .. ConfigJson
            .Default.AppConfig.Properties
            .Where( property => property.Get is not null && property.Name != SettingNames.SchemaVersion )
            .Select( property => property.Name )
    ];

    /// <summary>The whole configuration as JSON.</summary>
    internal static JsonObject Serialize( AppConfig config ) =>
        JsonSerializer.SerializeToNode( config, ConfigJson.Default.AppConfig )!.AsObject( );

    /// <summary>The whole configuration as JSON text.</summary>
    internal static string Text( AppConfig config ) => JsonSerializer.Serialize( config, ConfigJson.Default.AppConfig );

    /// <summary>One section as JSON, as it appears in the whole configuration's: its settings, or the keybindings' chord lists.</summary>
    internal static JsonObject Serialize( AppConfig config, string section )
    {
        var property = Properties[section];

        return JsonSerializer.SerializeToNode( property.Get!( config ), TypeOf( property ) )!.AsObject( );
    }

    /// <summary>
    /// <paramref name="config"/> with one section read back from <paramref name="settings"/>. Every other section, and the binding order the
    /// file named, stay the same instances, so what was derived from them still holds.
    /// </summary>
    internal static AppConfig With( AppConfig config, string section, JsonObject settings )
    {
        var property = Properties[section];
        var value = JsonSerializer.Deserialize( settings, TypeOf( property ) );
        if ( value is null )
        {
            throw new JsonException( "A settings section cannot be null." );
        }

        // The copy is not shared yet, so its section is set as deserialization sets it: through the generated init accessor.
        var next = config with { };
        property.Set!( next, value );

        return next;
    }

    /// <summary>The section's own record or collection, which an edit elsewhere can leave as the same instance.</summary>
    internal static object Value( AppConfig config, string section ) => Properties[section].Get!( config )!;

    /// <summary>Whether a section's record differs from the one the controls show; with nothing shown yet, every section has.</summary>
    internal static bool HasChanged( ConfigSnapshot? shown, ConfigSnapshot snapshot, string section ) =>
        shown is null || !ReferenceEquals( Value( shown.Config, section ), SettingsJson.Value( snapshot.Config, section ) );

    private static JsonTypeInfo TypeOf( JsonPropertyInfo property ) => ConfigJson.Default.GetTypeInfo( property.PropertyType )!;
}
