using System.Collections.Immutable;

namespace Wayscriber.Config;

/// <summary>
/// Editable revisions with FIFO I/O and optimistic publication. Failed saves retain every edit. It is the configuration's
/// <see cref="SettingsDocument{T}"/>, with the binding and font diagnostics of the edited configuration.
/// </summary>
public sealed class ConfigurationDocument
{
    private readonly AsyncLocal<bool> _skipFonts = new( );

    private readonly SettingsDocument<AppConfig> _document;

    public ConfigurationDocument( ConfigurationStore store )
    {
        ArgumentNullException.ThrowIfNull( store );

        WritePath = store.WritePath;
        _document = new( new ConfigurationDocumentPolicy( store, _skipFonts ) );
    }

    public bool SaveConflict => _document.SaveConflict;

    /// <summary>
    /// How many times the document took new content: each load, reload, discard and restored draft. It counts in the same step that replaces
    /// the content, so a control made to edit the content before can tell, whenever its report arrives, that it shows what the document no
    /// longer holds.
    /// </summary>
    public long Loads => _document.Loads;

    public bool BrokenFile => _document.BrokenFile;

    public AppConfig Config => _document.Value;

    /// <summary>The configuration as last loaded or saved, which a running overlay follows, without the unsaved edits.</summary>
    public AppConfig SavedConfig => _document.SavedValue ?? new AppConfig( );

    public bool Dirty => _document.Dirty;

    /// <summary>The edited configuration while it is unsaved, for a draft that outlives the window.</summary>
    public UnsavedEdit<AppConfig>? Unsaved => _document.Unsaved;

    /// <summary>The version of the file that the content was loaded from, saved as or edited from.</summary>
    public SettingsVersion? Version => _document.Version;

    public DocumentStatus StatusInfo => _document.Status;

    public string WritePath { get; }

    /// <summary>The values in the file that could not be used, which the next save resets to what the settings show.</summary>
    public ImmutableArray<SettingsIssue> UnusedValues =>
        [.. UnusableEntries.Outside( _document.FileIssues ).Where( issue => issue.Error == SettingsError.InvalidValue )];

    /// <summary>The whole entries in the file that could not be used, which every save keeps as they are written.</summary>
    public ImmutableArray<SettingsIssue> UnusedEntries => [.. _document.FileIssues.Where( issue => UnusableEntries.Position( issue ) is not null )];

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

    /// <summary>Loads the file, skipping font catalog wait when <paramref name="waitForFonts"/> is false and fonts are not yet ready.</summary>
    public Task LoadAsync( bool waitForFonts )
    {
        if ( waitForFonts )
        {
            return ReloadAsync( );
        }

        _skipFonts.Value = true;
        try
        {
            return _document.ReloadAsync( false );
        }
        finally
        {
            _skipFonts.Value = false;
        }
    }

    public Task<bool> ReloadAsync( bool discard = false ) => _document.ReloadAsync( discard );

    /// <summary>
    /// Takes a file that another program changed when nothing is unsaved, and otherwise reports the conflict; <paramref name="keep"/> when
    /// something is unsaved that the document does not hold.
    /// </summary>
    public Task<bool> FollowAsync( bool keep = false ) => _document.FollowAsync( keep );

    /// <summary>
    /// Takes back an edit kept from an earlier run, unless the document holds edits of its own. A draft does not carry the binding order, which
    /// only the file names.
    /// </summary>
    public Task<bool> RestoreAsync( UnsavedEdit<AppConfig> edit )
    {
        ArgumentNullException.ThrowIfNull( edit );
        var ordered = edit.Value with { KeybindingOrder = SavedConfig.KeybindingOrder };

        return _document.RestoreAsync( edit with { Value = ordered } );
    }

    public void Update( Func<AppConfig, AppConfig> change ) => _document.Update( change );

    public Task<bool> SaveAsync( bool overwrite = false, bool replaceBrokenFile = false ) => _document.SaveAsync( overwrite, replaceBrokenFile );
}

/// <summary>
/// How the configuration document reads, checks and writes its file. Edits are normalized; a file with an issue of its own (no key) is
/// broken unless the issue is a newer schema or a symbolic link, which no save replaces; key issues load with issues. A save checks the bindings.
/// </summary>
file sealed class ConfigurationDocumentPolicy( ConfigurationStore store, AsyncLocal<bool> skipFonts ) : ISettingsDocumentPolicy<AppConfig>
{
    public AppConfig Initial => new( );

    public byte[] Canonical( AppConfig value ) => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes( value, ConfigJson.Default.AppConfig );

    public AppConfig Normalize( AppConfig edited ) => edited.Normalize( );

    public async Task<DocumentFile<AppConfig>> LoadAsync( )
    {
        var loaded = await store
            .LoadAsync( waitForFonts: !skipFonts.Value )
            .ConfigureAwait( false );

        return new( loaded.Config, loaded.Version, LoadedStatus( loaded ) )
        {
            Unsupported = UnsupportedRefusal( loaded ),
            Broken = BrokenRefusal( loaded ),
            Issues = KeyIssues( loaded )
        };
    }

    /// <summary>What is wrong with single keys of the file; a file that cannot be read at all has its status for that.</summary>
    private static ImmutableArray<SettingsIssue> KeyIssues( ConfigLoadResult loaded ) =>
    [
        .. loaded.Issues
            .Where( issue => issue.Key is not null )
            .Select( issue => new SettingsIssue( issue.Key!, issue.Error ) )
    ];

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
        if ( IsLink( loaded ) )
        {
            return new( DocumentStatusKind.WriteBlocked ) { ConfigIssues = loaded.Issues, IsWrite = true };
        }

        if ( !HasUnsupportedSchema( loaded ) )
        {
            return null;
        }

        return new( DocumentStatusKind.UnsupportedSchema, SettingsError.UnsupportedSchema ) { FileName = Path.GetFileName( loaded.WritePath ), IsWrite = true };
    }

    private static DocumentStatus? BrokenRefusal( ConfigLoadResult loaded )
    {
        if ( !loaded.HasFileError || HasUnsupportedSchema( loaded ) || IsLink( loaded ) )
        {
            return null;
        }

        return new( DocumentStatusKind.WriteBlocked ) { ConfigIssues = loaded.Issues, IsWrite = true };
    }

    private static bool IsLink( ConfigLoadResult loaded ) => loaded.FileIssue?.Error == SettingsError.SymbolicLink;

    private static bool HasUnsupportedSchema( ConfigLoadResult loaded ) => loaded.Issues.Any( issue => issue.Error == SettingsError.UnsupportedSchema );
}
