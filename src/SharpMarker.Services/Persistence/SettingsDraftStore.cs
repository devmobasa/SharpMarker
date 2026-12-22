using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Styles;

namespace SharpMarker.Services.Persistence;

/// <summary>What Settings held unsaved when it had to close: the edited configuration, the edited style library, or both.</summary>
public sealed record SettingsDraft( UnsavedEdit<AppConfig>? Config, UnsavedEdit<StyleLibrary>? Styles );

/// <summary>One document of a draft as the file holds it, with the path and the fingerprint of the file version it was edited from.</summary>
internal sealed record StoredEdit( string Path, string Fingerprint, JsonElement Value );

internal sealed record StoredSettingsDraft( int SchemaVersion, StoredEdit? Config, StoredEdit? Styles );

[JsonSourceGenerationOptions( PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow, AllowDuplicateProperties = false )]
[JsonSerializable( typeof( StoredSettingsDraft ) )]
internal partial class SettingsDraftJson : JsonSerializerContext;

/// <summary>
/// The draft Settings leaves in the state folder when it closes without the chance to ask about unsaved edits, as when its owner ends or the
/// session logs out. It is published as the settings files are: a private file, written whole under a lock. A custom settings file has a
/// draft of its own, so it never meets the edits of another file.
/// </summary>
public sealed class SettingsDraftStore
{
    private const int SchemaVersion = 1;

    private const string DraftName = "settings-draft";

    private const string Extension = ".json";

    private const int CustomSuffixLength = 16;

    private readonly SettingsFile<StoredSettingsDraft> _file;

    /// <param name="configPath">The settings file being edited, which is the profile's own unless a launch named another.</param>
    public SettingsDraftStore( AppPaths paths, string configPath, FileOperations? files = null )
    {
        ArgumentNullException.ThrowIfNull( paths );

        FilePath = Path.Combine( paths.StateDirectory, DraftName + Suffix( paths, configPath ) + Extension );
        _file = new( FilePath, SettingsDraftJson.Default.StoredSettingsDraft, static draft => draft, files ?? FileOperations.Durable,
            StorageLimits.SettingsDraftBytes, maximumSchemaVersion: SchemaVersion );
    }

    public string FilePath { get; }

    /// <summary>The draft on disk; none when there is none or it cannot be read, which leaves the file for recovery by hand.</summary>
    public SettingsDraft? Load( )
    {
        if ( _file.Read( ).Value is not { } stored )
        {
            return null;
        }

        try
        {
            var config = Edit( stored.Config, ConfigJson.Default.AppConfig );
            var styles = Edit( stored.Styles, StyleLibrarySerialization.TypeInfo );

            return config is null && styles is null ? null : new( config, styles );
        }
        catch ( Exception error ) when ( error is JsonException or ArgumentException or InvalidOperationException )
        {
            return null;
        }
    }

    /// <summary>Writes the draft over an earlier one, whoever wrote that.</summary>
    public SettingsWriteResult Save( SettingsDraft draft )
    {
        ArgumentNullException.ThrowIfNull( draft );
        var stored = new StoredSettingsDraft( SchemaVersion, Stored( draft.Config, ConfigJson.Default.AppConfig ),
            Stored( draft.Styles, StyleLibrarySerialization.TypeInfo ) );

        // The newest edits win, so the save is over the version the file has now, not the one an earlier read found.
        var current = _file.Read( );

        return _file.Save( stored, current.Version );
    }

    public SettingsWriteResult Delete( ) => _file.Delete( );

    private static string Suffix( AppPaths paths, string configPath )
    {
        var full = Path.GetFullPath( configPath );
        if ( full == Path.GetFullPath( paths.Config ) )
        {
            return "";
        }

        var hash = SHA256.HashData( Encoding.UTF8.GetBytes( full ) );

        return "-" + Convert.ToHexStringLower( hash )[..CustomSuffixLength];
    }

    private static StoredEdit? Stored<T>( UnsavedEdit<T>? edit, JsonTypeInfo<T> type ) where T : class
    {
        if ( edit is null )
        {
            return null;
        }

        return new( edit.Version.Path, edit.Version.Fingerprint, JsonSerializer.SerializeToElement( edit.Value, type ) );
    }

    private static UnsavedEdit<T>? Edit<T>( StoredEdit? stored, JsonTypeInfo<T> type ) where T : class
    {
        if ( stored?.Value.Deserialize( type ) is not { } value )
        {
            return null;
        }

        return new( value, new( stored.Path, stored.Fingerprint ) );
    }
}
