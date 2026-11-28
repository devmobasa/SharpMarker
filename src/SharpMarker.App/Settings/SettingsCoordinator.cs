using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Styles;

namespace SharpMarker.App;

/// <summary>
/// What a reload asks of the rest of the application at its two points: the desktop is told what the watcher read, applied or not; and a
/// changed toggle shortcut ends a hold and rebinds the portal's shortcut, before the reload applies the rest.
/// </summary>
internal sealed record ReloadHooks( Action<ConfigLoadResult> ConfigurationRead, Action ToggleShortcutChanged );

/// <summary>
/// The application's settings on the owner thread: the one runtime configuration and the text of the interface language, the accepted
/// configuration file and its reloads, the overlay's saved preferences, the desktop appearance, the font catalogue, the style library and
/// the settings worker that writes them all, in order. Configuration failures are told through the failure gateway.
/// </summary>
internal sealed partial class SettingsCoordinator(
    OwnerContext context,
    FailureGateway failures,
    SessionPersistence persistence,
    SettingsSetup setup,
    ReloadHooks hooks ) : IOwnerParticipant
{
    private readonly InteractionController _controller = context.Controller;

    private readonly OwnerCompletionQueue<OwnerResult> _completions = context.Completions;

    private readonly ILogger _logger = context.Logger;

    private readonly LaunchOptions _launch = context.Launch;

    private readonly IOwnerHost _host = context.Host;

    private readonly FailureGateway _failures = failures;

    private readonly SessionPersistence _persistence = persistence;

    private readonly ReloadHooks _hooks = hooks;

    private readonly LiveConfiguration _configuration = setup.Configuration;

    private readonly ApplicationLanguages _languages = setup.Languages;

    /// <summary>The board a launch starts on, by its id, from --mode.</summary>
    private readonly string? _mode = context.Launch.Mode;

    /// <summary>The application's one runtime configuration.</summary>
    internal AppConfig Config { get; private set; } = setup.Config;

    /// <summary>The application text in the selected interface language.</summary>
    internal ApplicationText LanguageText { get; private set; } = setup.LanguageText;

    /// <summary>The configuration file as last accepted, with its issues.</summary>
    internal ConfigLoadResult Loaded => _configuration.Snapshot;

    /// <summary>The configuration watcher while the owner loop runs; a stale read asks it to read the file again.</summary>
    internal ConfigurationWatcher? Watcher { get; set; }

    public bool TryHandle( Effect effect )
    {
        if ( PreferenceEffect( effect ) )
        {
            return true;
        }

        if ( effect is not SaveStyleLibrary styles )
        {
            return false;
        }

        SaveStyles( styles );

        return true;
    }

    public bool TryAnswer( OwnerResult result )
    {
        if ( result is not AppearanceObserved appearance )
        {
            return false;
        }

        ObserveAppearance( appearance );

        return true;
    }

    public bool TryHandle( OwnerResult result )
    {
        switch ( result )
        {
            case StyleLibraryChanged styles:
                _styleSync.Changed( styles.Read );

                return true;
            case ConfigChanged changed:
                ReloadConfiguration( changed.Result );

                return true;
            case FontsFound found:
                ConfigureFonts( found.Catalog );

                return true;
            case SettingWritten written:
                AcceptSettingWritten( written );

                return true;
            default:
                return false;
        }
    }

    /// <summary>Configuration issues read at launch wait for the first showing; the board owns repeated condition identities.</summary>
    internal void RememberStartupIssues( )
    {
        if ( Loaded.Issues.Length > 0 )
        {
            RememberStartupFailure( );
        }
    }

    private void ReloadConfiguration( ConfigLoadResult loaded )
    {
        _hooks.ConfigurationRead( loaded );

        if ( !loaded.HasFileError && SessionConfigPolicy.HasInvalidSessionConfiguration( loaded ) )
        {
            RememberConfigurationIssues( loaded, reload: true );

            return;
        }

        if ( !_configuration.TryReload( loaded ) )
        {
            var stale = _configuration.IsStale( loaded );
            if ( stale )
            {
                Watcher?.RequestReload( );
            }

            if ( loaded.HasFileError )
            {
                RememberConfigurationIssues( loaded, reload: true );
            }
            else if ( !stale )
            {
                RememberConfigurationIssues( loaded );
            }

            return;
        }

        var previousShortcut = Config.Daemon.ToggleShortcut;
        Adopt( _appearance.Apply( _launch.ForRuntime( _configuration.ForRuntime( _mode ) ) ) );
        if ( previousShortcut != Config.Daemon.ToggleShortcut )
        {
            _hooks.ToggleShortcutChanged( );
        }

        _ = ReadAppearanceAsync( );
        LanguageText = ResolveLanguage( _languages, Config, _logger );
        var preferences = _uiStore.Reconfigure( Config );
        RunConfigurationEffects( );

        RememberConfigurationIssues( loaded );

        _controller.RestoreToolbar( preferences.Toolbar );
        if ( preferences.NeedsSave )
        {
            WriteSettings( SettingsWriteKind.OverlayPreferences, _uiStore.PrepareSave( ), announceSuccess: false );
        }

        if ( SystemFontCatalog.Ready is { } fonts )
        {
            _controller.ConfigureFonts( fonts );
        }

        if ( _host.Overlay?.HasActivated == true )
        {
            _controller.ReportInterfaceFontCoverage( _languages.ContainsGlyph );
        }
    }

    /// <summary>
    /// The application's one runtime configuration changes only here, from a reload, a language or appearance change, a setting the overlay
    /// saves or monitor roles the application fills in, and the session's settings follow it. Own saves read back as unchanged and bring no
    /// reload, so every save adopts what it writes.
    /// </summary>
    internal void Adopt( AppConfig config )
    {
        Config = config;
        _persistence.Settings = config.Session;
        _persistence.RuntimeUndoLimit = config.Drawing.UndoLimit;
    }

    private void RunConfigurationEffects( )
    {
        foreach ( var effect in _controller.ApplyConfiguration( Config, LanguageText.Runtime ).Effects )
        {
            // The store has already reconciled these choices; a reload publishes its complete snapshot itself.
            if ( effect is not SaveOverlayPreferences )
            {
                _host.Effects( effect );
            }
        }
    }

    /// <summary>A language chosen in the overlay shows at once, as its own save reads back as unchanged and brings no reload.</summary>
    private void ApplyInterfaceLanguage( AppConfig config )
    {
        Adopt( config );
        LanguageText = ResolveLanguage( _languages, Config, _logger );
        RunConfigurationEffects( );
    }

    /// <summary>The application text for the language <paramref name="config"/> selects; a language that cannot be used is logged.</summary>
    internal static ApplicationText ResolveLanguage( ApplicationLanguages languages, AppConfig config, ILogger logger )
    {
        var selected = languages.Resolve( config.Ui.Language );
        var language = selected.Resolution;
        if ( language.Diagnostic is { } diagnostic )
        {
            logger.LogWarning( "{Diagnostic}", diagnostic );
        }

        return selected.Text;
    }
}

/// <summary>
/// What the settings coordinator starts from, made before the controller exists: the accepted configuration, the runtime configuration
/// and language text derived from it, and the shipped languages.
/// </summary>
internal sealed record SettingsSetup( LiveConfiguration Configuration, AppConfig Config, ApplicationText LanguageText, ApplicationLanguages Languages );
