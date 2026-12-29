using System.Collections.Immutable;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Tessera;
using Wayscriber.Config;
using Wayscriber.Configurator.Model;
using Wayscriber.Services.Diagnostics;
using Wayscriber.Services.Integration;
using Wayscriber.Services.Shortcuts;
using Wayscriber.Services.Styles;
using Path = Avalonia.Controls.Shapes.Path;

namespace Wayscriber.Configurator;

/// <summary>
/// Controls edit the Config document; publication and conflicts stay in the Config library. The window follows the About window's
/// design: a section list at the left, the selected section's cards at the right, and a save bar that says whether edits are saved.
/// </summary>
public sealed partial class EditorWindow : Window
{
    private const double DefaultWindowHeight = 872;

    private ConfiguratorText _text;

    private readonly ConfiguratorLanguages _languages;

    /// <summary>The settings and the style library, with the save session over both and the build and load guard of the controls.</summary>
    private readonly SettingsSession _session;

    private readonly (bool OwnerBound, bool MacPreview, bool WindowsPreview, Action<string, bool>? RequireSessionAvailable,
        IntegrationSetup? IntegrationSetup) _platform;

    private readonly SettingsSidebar _sidebar;

    private readonly ChangedSettingsView _changes;

    private readonly ListBox _sections = new( );

    private readonly ScrollViewer _page = new( );

    /// <summary>The pages of the current build, by section, in the order they were built.</summary>
    private readonly Dictionary<string, ISettingsPage> _pages = [];

    private readonly HyprlandKeySource? _hyprland;

    private readonly Func<string> _launcher;

    private string _section;

    private readonly ConfiguratorFieldTarget? _startupField;

    private bool _focusedOnOpen;

    /// <summary>Whether the controls are being brought up to date with the draft, which the fields with edit paths of their own read too.</summary>
    private readonly QuietUpdate _quiet = new( );

    private AboutWindow? _about;

    private readonly SavedSessionsSource? _savedSessions;

    /// <param name="savedSessions">The recent list and folder opener behind the Session page's Saved sessions card; without one the card is left out.</param>
    public EditorWindow( ConfigurationDocument document, ConfiguratorText text, bool ownerBound = false, string? section = null, string? search = null,
        StyleLibraryDocument? styles = null, UiLanguageEnvironment? languageEnvironment = null,
        ConfiguratorFieldTarget? field = null, SavedSessionsSource? savedSessions = null )
        : this( document, text, ConfiguratorLanguages.Shipped, ownerBound, section, search, styles, languageEnvironment, field,
            savedSessions: savedSessions )
    {
    }

    internal EditorWindow( ConfigurationDocument document, ConfiguratorText text, ConfiguratorLanguages languages, bool ownerBound = false,
        string? section = null, string? search = null, StyleLibraryDocument? styles = null, UiLanguageEnvironment? languageEnvironment = null,
        ConfiguratorFieldTarget? field = null, Func<int, bool>? containsInterfaceGlyph = null, HyprlandKeySource? hyprland = null,
        SavedSessionsSource? savedSessions = null, Func<string>? launcher = null, Func<CancellationToken, Task<ShortcutSetup>>? detectShortcut = null,
        bool macPreview = false, bool windowsPreview = false, Action<string, bool>? requireSessionAvailable = null,
        IntegrationSetup? integrationSetup = null )
    {
        _languages = languages;
        _launcher = launcher ?? HyprlandBindText.InstalledLauncher;
        _hyprland = hyprland;
        _savedSessions = savedSessions;
        _detectShortcut = detectShortcut ?? DetectShortcutAsync;
        _languageEnvironment = languageEnvironment ?? new UiLanguageEnvironment( );
        _text = text;
        _interfaceFontNotice = new( containsInterfaceGlyph ?? ContainsInterfaceGlyph );
        UpdateInterfaceFontNotice( );
        ConfiguratorLanguage.ApplyCulture( _text.Language, _formatCulture, _originalUiCulture );
        _session = new SettingsSession( document, styles ?? DefaultStyles( document ), windowsPreview ? WindowsPreviewSettings.SettingSupported : null );
        _platform = (ownerBound, macPreview, windowsPreview, requireSessionAvailable, integrationSetup);
        Title = _text.Editor.WindowTitle;
        Width = 960;
        Height = DefaultWindowHeight;
        MinWidth = 640;
        MinHeight = 440;
        CompanionTheme.Kit.Install( this );
        SettingsTheme.ApplyText( this, _text.Controls );

        Saving = new SaveFlow( SaveHost( ) );
        Closing += ( _, args ) => Saving.AskBeforeClosing( args );

        var groups = AvailableGroups( );
        var sections = SettingsSections.Flatten( groups );
        if ( section is not null && !ConfiguratorSections.IsValid( section ) )
        {
            throw new ArgumentException( "Unknown Settings section.", nameof( section ) );
        }

        _section = section ?? sections[0];
        if ( field is not null && (SettingsSections.PageOf( field.Section ) != SettingsSections.PageOf( _section ) ||
                                  ConfiguratorFieldTarget.Parse( field.ToString( ) ) is null) )
        {
            throw new ArgumentException( "Unknown Settings field or mismatched section.", nameof( field ) );
        }

        _section = SettingsSections.PageOf( _section );
        _startupField = SectionSupported( _section ) ? field : null;
        if ( !SectionSupported( _section ) )
        {
            _section = sections[0];
        }

        _sidebarRead = new LatestRead<DoctorReport?>( stop => DiagnosticsSource( stop ), ShowSidebarReport );
        _sidebar = new SettingsSidebar( _sections, ( ) => _text );
        _search = new SearchController( SearchHost( ) );
        _changes = new ChangedSettingsView( ChangedSettingsHost( ) );
        _languageSwitch = new LanguageSwitch( this, ( ) => _pages, _quiet );
        Content = Shell( groups );
        ListenForNavigation( );
        ListenForSidebarStatus( );
        SettingsInput.Listen( this, OnShortcut );
        Opened += ( _, _ ) => FocusOnOpen( );
        PropertyChanged += ( _, args ) =>
        {
            if ( args.Property == IsEnabledProperty )
            {
                FocusOnOpen( );
            }
        };

        TesseraKit.ShowKeyboardFocus( _sections );
        _sections.SelectionChanged += ( _, _ ) => OnSectionChosen( );

        BuildUnlessLoading( );
        _search.Start( search );
        Closed += ( _, _ ) => ClosePreviews( );
        ScalingChanged += ( _, _ ) =>
        {
            StylePreviewImage.RequestVisible( this );
            foreach ( var page in _pages.Values )
            {
                page.Rescale( );
            }
        };
    }
}
