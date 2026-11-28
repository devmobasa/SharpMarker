using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>
/// Editable revisions with FIFO I/O and optimistic publication. Failed saves retain every edit. It is the configuration's
/// <see cref="SettingsDocument{T}"/>, with the binding and font diagnostics of the edited configuration.
/// </summary>
public sealed class ConfigurationDocument( ConfigurationStore store )
{
    private readonly SettingsDocument<AppConfig> _document = new( new ConfigurationDocumentPolicy( store ) );

    public bool SaveConflict => _document.SaveConflict;

    /// <summary>
    /// How many times the document took its content from the file: each load, reload and discard. It counts in the same step that replaces
    /// the content, so a control made to edit the content before can tell, whenever its report arrives, that it shows what the document no
    /// longer holds.
    /// </summary>
    public long Loads => _document.Loads;

    public bool BrokenFile => _document.BrokenFile;

    public AppConfig Config => _document.Value;

    /// <summary>The configuration as last loaded or saved, which a running overlay follows, without the unsaved edits.</summary>
    public AppConfig SavedConfig => _document.SavedValue ?? new AppConfig( );

    public bool Dirty => _document.Dirty;

    public DocumentStatus StatusInfo => _document.Status;

    public string WritePath { get; } = store.WritePath;

    public ImmutableArray<BindingIssue> BindingIssues => BindingValidation.Diagnose( Config );

    public ImmutableArray<SettingsIssue> FontIssues => CollectFontIssues( );

    private ImmutableArray<SettingsIssue> CollectFontIssues( )
    {
        var fonts = SystemFontCatalog.Ready;
        if ( fonts is null )
        {
            return [];
        }

        return [.. fonts.Validate( Config.Drawing ), .. fonts.Validate( Config.Overlay )];
    }

    public Task LoadAsync( ) => ReloadAsync( );

    public Task<bool> ReloadAsync( bool discard = false ) => _document.ReloadAsync( discard );

    public void Update( Func<AppConfig, AppConfig> change ) => _document.Update( change );

    public Task<bool> SaveAsync( bool overwrite = false, bool replaceBrokenFile = false ) => _document.SaveAsync( overwrite, replaceBrokenFile );
}

/// <summary>
/// How the configuration document reads, checks and writes its file. Edits are normalized; a file with an issue of its own (no key) is
/// broken unless the issue is a newer schema, which no save replaces; key issues load with issues. A save checks the bindings.
/// </summary>
file sealed class ConfigurationDocumentPolicy( ConfigurationStore store ) : ISettingsDocumentPolicy<AppConfig>
{
    public AppConfig Initial => new( );

    public byte[] Canonical( AppConfig value ) => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes( value, ConfigJson.Default.AppConfig );

    public AppConfig Normalize( AppConfig edited ) => edited.Normalize( );

    public async Task<DocumentFile<AppConfig>> LoadAsync( )
    {
        var loaded = await store
            .LoadAsync( )
            .ConfigureAwait( false );

        return new( loaded.Config, loaded.Version, LoadedStatus( loaded ) ) { Unsupported = UnsupportedRefusal( loaded ), Broken = BrokenRefusal( loaded ) };
    }

    public DocumentStatus? Validate( AppConfig value )
    {
        var issues = BindingValidation.Diagnose( value, includeCollisions: false );
        if ( issues.IsEmpty )
        {
            return null;
        }

        return new( DocumentStatusKind.ValidationFailed ) { BindingIssues = issues };
    }

    public SettingsWriteResult Save( AppConfig value, SettingsVersion expected ) => store.Save( value, expected );

    public DocumentStatus Status( DocumentStatusKind kind, SettingsError? error = null ) => new( kind, error );

    private static DocumentStatus LoadedStatus( ConfigLoadResult loaded )
    {
        if ( HasUnsupportedSchema( loaded ) )
        {
            return new( DocumentStatusKind.UnsupportedSchema, SettingsError.UnsupportedSchema )
            { ConfigIssues = loaded.Issues };
        }

        if ( loaded.HasFileError )
        {
            return new( DocumentStatusKind.ReadFailed )
            {
                ConfigIssues = loaded.Issues
            };
        }

        if ( loaded.Issues.IsEmpty )
        {
            return new( DocumentStatusKind.Loaded );
        }

        return new( DocumentStatusKind.LoadedWithIssues ) { ConfigIssues = loaded.Issues };
    }

    private static DocumentStatus? UnsupportedRefusal( ConfigLoadResult loaded )
    {
        if ( !HasUnsupportedSchema( loaded ) )
        {
            return null;
        }

        return new( DocumentStatusKind.UnsupportedSchema, SettingsError.UnsupportedSchema ) { FileName = Path.GetFileName( loaded.WritePath ), IsWrite = true };
    }

    private static DocumentStatus? BrokenRefusal( ConfigLoadResult loaded )
    {
        if ( !loaded.HasFileError || HasUnsupportedSchema( loaded ) )
        {
            return null;
        }

        return new( DocumentStatusKind.WriteBlocked ) { ConfigIssues = loaded.Issues, IsWrite = true };
    }

    private static bool HasUnsupportedSchema( ConfigLoadResult loaded ) => loaded.Issues.Any( issue => issue.Error == SettingsError.UnsupportedSchema );
}
