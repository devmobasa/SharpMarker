using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services.Styles;

namespace SharpMarker.App;

internal sealed partial class SettingsCoordinator
{
    private readonly AppPaths _paths = context.Paths;

    private Task _settingsWork = Task.CompletedTask;

    private UiPreferencesStore _uiStore = null!;

    private readonly PaletteRecentsStore _paletteRecents = new( context.Paths );

    private StyleLibrarySync _styleSync = null!;

    private SettingsWriteKind? _failedWrite;

    /// <summary>The settings worker: every write queued so far, in order. The owner loop rethrows its failure; shutdown waits for it.</summary>
    internal Task Work => _settingsWork;

    /// <summary>The style library file, which the owner loop's watcher reads again when it changes.</summary>
    internal StyleLibraryStore StyleStore { get; private set; } = null!;

    /// <summary>The file version of the style library's last load or save, which the watcher compares a new read with.</summary>
    internal SettingsVersion? StyleVersion => _styleSync.Version;

    /// <summary>Loads the style library at startup; a file that cannot be read keeps the built-ins and holds its failure.</summary>
    internal void StartStyleLibrary( )
    {
        StyleStore = new( _paths.Styles );
        _styleSync = new( StyleStore, _controller,
            ( message, button, isCurrent ) => _failures.Tell( message, button, FailureKind.StyleLibrary, isCurrent ) );
        _styleSync.Start( );
    }

    /// <summary>Loads the overlay's saved toolbar and overlay preferences at startup, saving them at once when the store reconciled them.</summary>
    internal void LoadPreferences( )
    {
        _uiStore = new UiPreferencesStore( _paths, Loaded.Config.Toolbar, overlayConfig: Config );
        var preferences = _uiStore.Load( );
        _controller.RestoreToolbar( preferences.Toolbar );
        _controller.ConfigureOverlayPreferences( preferences.Overlay );
        _controller.RestorePaletteRecents( _paletteRecents.Load( ) );
        if ( preferences.NeedsSave )
        {
            WriteSettings( SettingsWriteKind.OverlayPreferences, _uiStore.PrepareSave( ), announceSuccess: false );
        }
    }

    private bool PreferenceEffect( Effect effect )
    {
        switch ( effect )
        {
            case SaveToolbar toolbar:
                WriteSettings( SettingsWriteKind.ToolbarPreferences, _uiStore.PrepareSave( toolbar.Config ) );

                return true;
            case SaveOverlayPreferences overlay:
                WriteSettings( SettingsWriteKind.OverlayPreferences, _uiStore.PrepareSave( overlay: overlay.Preferences ), announceSuccess: false );

                return true;
            case SavePaletteRecents palette:
                WriteSettings( SettingsWriteKind.PaletteRecents, ( ) => _paletteRecents.Save( palette.Recents ), announceSuccess: false );

                return true;
            case ChangeInterfaceLanguage language:
                ApplyInterfaceLanguage( language.Config );

                return true;
            case SaveConfiguration changed:
                Adopt( changed.Config );
                var authored = _launch.ForPersistence( changed.Config, Loaded.Config );
                WriteSettings( SettingsWriteKind.Configuration, _configuration.PrepareSave( authored, _mode ),
                    _configuration.PersistedConfig( authored, _mode ), failure: changed.FailureButton );

                return true;
            default:
                return false;
        }
    }

    private void SaveStyles( SaveStyleLibrary styles )
    {
        var edited = new StyleLibrary( StyleLibrary.CurrentSchemaVersion, styles.Presets, styles.Palettes ) { Slots = styles.Slots };
        var queuedAt = _styleSync.Epoch;
        var token = _styleSync.Register( edited );
        WriteSettings( SettingsWriteKind.StyleLibrary, ( ) => _styleSync.Save( edited, queuedAt, token ), announceSuccess: styles.AnnounceSuccess,
            failure: SettingsButton.EditPresets );
    }

    private void AcceptSettingWritten( SettingWritten written )
    {
        if ( written.Result.Success && _failedWrite == written.Kind )
        {
            _failedWrite = null;
            _failures.Withdraw( FailureKind.SettingsWrite );
        }

        if ( written.Config is { } savedConfig )
        {
            _configuration.AcceptSave( savedConfig, written.Result );
        }

        if ( written is { Kind: SettingsWriteKind.StyleLibrary, Result.Error: SettingsError.Conflict } )
        {
            _styleSync.Conflicted( );
        }
        else if ( !written.Result.Success )
        {
            _failedWrite = written.Kind;
            TellSettingsFailure( written );
        }
        else if ( written is { Kind: SettingsWriteKind.StyleLibrary, AnnounceSuccess: true } )
        {
            _controller.Tell( _controller.UiText.AppNotices.StyleSaved );
        }
    }

    /// <param name="failure">The button a failed write offers, which opens Settings where the setting is; none tells the failure plainly.</param>
    internal void WriteSettings( SettingsWriteKind kind, Func<SettingsWriteResult> write, AppConfig? savedConfig = null, bool announceSuccess = true,
        SettingsButton? failure = null ) => QueueSettingsWork( ( ) =>
    {
        var result = write( );
        _completions.Post( new SettingWritten( kind, result, savedConfig, announceSuccess, failure ) );
    } );

    /// <summary>Runs <paramref name="work"/> on the settings worker, after every write queued before it.</summary>
    internal void QueueSettingsWork( Action work )
    {
        _settingsWork = _settingsWork.ContinueWith( previous =>
        {
            previous
                .GetAwaiter( )
                .GetResult( );

            work( );
        }, CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default );
    }
}
