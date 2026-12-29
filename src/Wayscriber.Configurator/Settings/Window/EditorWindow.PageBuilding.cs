using Avalonia.Controls;
using Avalonia.Threading;
using Wayscriber.Config;
using Wayscriber.Configurator.Model;
using ConfigTokens = global::Wayscriber.Config;

namespace Wayscriber.Configurator;

/// <summary>Building the section pages: once the documents load, again on a rebuild, and each page the first time it shows.</summary>
public sealed partial class EditorWindow
{
    internal WindowsPreviewDiagnosticsPage.LogAccess? WindowsLog { get; set; }

    private System.Collections.Immutable.ImmutableArray<SettingsSections.Group> AvailableGroups( ) =>
        SettingsSections.Arrange( SettingsSections.Available( ).Where( SectionSupported ).ToArray( ) );

    private bool SectionSupported( string section ) => !_platform.WindowsPreview || WindowsPreviewSettings.SectionSupported( section );

    private bool SettingSupported( string section, string key ) => !_platform.WindowsPreview || WindowsPreviewSettings.SettingSupported( section, key );

    private bool SearchResultSupported( SearchResult result ) =>
        (!_platform.WindowsPreview || WindowsPreviewSettings.SearchResultSupported( result, Snapshot )) &&
        (!_platform.MacPreview || MacDiagnosticsPage.IsSearchResultSupported( result ));

    /// <summary>How many times the window built its pages from the document, which the session counts; a test holds opening to one build.</summary>
    internal int Builds => _session.Builds;

    /// <summary>
    /// Rebuilds the section pages from the document, keeping the selected section and the keybinding search. The pages built before are
    /// built again, so a language switch finds the drafts it restores, and the shown one; the others wait until they first show.
    /// </summary>
    public void Rebuild( )
    {
        // Only a language switch restores drafts and filters; document rebuilds retain the base navigation state.
        var search = Bindings?.SearchText ?? "";
        var selectedBoard = Boards?.SelectedId;

        var built = SettingsSections.PagesToRebuild( _pages.Keys, _section );

        _session.StartBuild( );
        RetirePreviewViews( );
        _pages.Clear( );
        _issueViews.Clear( );
        _toolbar = null;
        _monitors.Card = null;
        var snapshot = Snapshot;
        foreach ( var section in SettingsSections.Order.Where( built.Contains ) )
        {
            _pages[section] = BuildPage( section, snapshot, search, selectedBoard );
        }

        RefreshPrerequisites( snapshot, _ => true );
        _shown = snapshot;

        // The pane shows again what it showed: the same view, with the sidebar following it.
        ShowSelection( );
        ShowPage( );

        RefreshStatus( );
    }

    /// <summary>
    /// Builds the window over a loaded document. The application opens the window before its documents load and builds it once they have,
    /// through <see cref="AcceptLoaded"/>; until then the section is selected and the save bar says it is loading.
    /// </summary>
    private void BuildUnlessLoading( )
    {
        if ( _session.Document.StatusInfo.Kind != DocumentStatusKind.Loading )
        {
            Rebuild( );

            return;
        }

        ShowSelection( );
        RefreshStatus( );
    }

    /// <summary>Shows loaded settings or a pending release card in the saved language, without replaying loading
    /// defaults as drafts.</summary>
    internal void AcceptLoaded( ConfiguratorText text, string? releaseSection = null )
    {
        _section = releaseSection ?? _section;
        if ( !ApplyLanguage( text, replayDrafts: false ) )
        {
            Rebuild( );
        }

        WhatsNewPage.PrepareStartupHeading( releaseSection, _page.Content, text );
    }

    /// <summary>A section's page, built the first time it is asked for, with its rows dimmed, marked and counted as the draft has them.</summary>
    private Control Page( string section )
    {
        section = SettingsSections.PageOf( section );
        if ( _pages.TryGetValue( section, out var page ) )
        {
            return page.View;
        }

        // Showing a page is not an edit: its markers, counts and issues follow at once, without opening a frame's batch of edits.
        BuildMissingPages( [section] );
        RefreshStatus( );

        return _pages[section].View;
    }

    /// <summary>
    /// Builds the pages of these sections that are not built yet, without refreshing the status, as the Changed view needs them to describe
    /// its rows; says whether it built any.
    /// </summary>
    private bool BuildMissingPages( IEnumerable<string> sections )
    {
        var snapshot = Snapshot;
        var missing = GeneratedPageBuilder.AddMissing( sections, _pages, section => BuildPage( section, snapshot ) );
        RefreshPrerequisites( snapshot, section => missing.Contains( SettingsSections.PageOf( section ) ) );

        return missing.Count > 0;
    }

    /// <summary>The status once more at the dispatcher's next background work, as after pages were built while it was refreshing.</summary>
    private void RefreshStatusLater( )
    {
        _statusStale = true;
        if ( _statusQueued )
        {
            return;
        }

        _statusQueued = true;
        Dispatcher.UIThread.Post( RefreshQueuedStatus, DispatcherPriority.Background );
    }

    /// <summary>One section's page from the snapshot: a page of its own for the sections that have one, else its generated rows.</summary>
    private ISettingsPage BuildPage( string section, ConfigSnapshot snapshot, string search = "", string? selectedBoard = null )
    {
        switch ( section )
        {
            case RenderProfileNames.Section:
                return new RenderProfilesPage( _session.Document, RefreshAfterEdit, _text, ( ) => PreviewRenderer, PaletteColors,
                    _session.CurrentBuild( ) );
            case SettingNames.Boards:
                var boardRows = GeneratedSettingsPage.RowsOnly( SettingNames.Boards, BoardKeys.All, snapshot, PageHost( ) );

                return new BoardsPage( _session.Document, boardRows, RefreshAfterEdit, _text, _formatCulture, ( ) => PreviewRenderer, selectedBoard,
                    _session.CurrentBuild( ) );
            case ConfigTokens.TokenNames.Keybindings:
                return new KeybindingsPage( _session.Document, search, RefreshStatusSoon, Rebuild, _text, _hyprland, OpenSetting, _launcher,
                    _session.CurrentBuild( ), windowsPreview: _platform.WindowsPreview );
            case PropertyNames.Background when _platform.MacPreview:
                return new CompanionPlatform.UnavailablePage( _text.Interface.MacPreviewUnavailable );
            case PropertyNames.Background:
                return new BackgroundPage( _text, setup: _platform.IntegrationSetup, ownerBound: _platform.OwnerBound,
                    openShortcuts: ( ) => ShowSection( ConfiguratorSections.Keybindings ) );
            case ConfiguratorSections.Diagnostics when _platform.WindowsPreview:
                return new WindowsPreviewDiagnosticsPage( _text, _monitors, WindowsLog );
            case ConfiguratorSections.Diagnostics when _platform.MacPreview:
                return new MacDiagnosticsPage( _text );
            case ConfiguratorSections.Diagnostics:
                return new DiagnosticsPage( _text, stop => DiagnosticsSource( stop ), navigate: OpenDiagnosticFix,
                    performance: stop => PerformanceSource( stop ) );
            case ConfiguratorSections.Presets:
                return new PresetsPage( _session.Styles, ( ) => _session.Document.Config, RefreshStatusSoon, _text, ( ) => PreviewRenderer,
                    _session.CurrentBuild( ) );
            case ConfiguratorSections.WhatsNew:
                return new WhatsNewPage( _text, BuildInfo.Parse( CompanionLaunch.OwnBuild ),
                    target => OpenSetting( target.Section, target.Key ), DismissWhatsNew );
            default:
                return GeneratedPageBuilder.Build( section, snapshot, PageHost( ), _pages );
        }
    }

    /// <summary>The Keybindings page, when the current build has it.</summary>
    private KeybindingsPage? Bindings => _pages.GetValueOrDefault( ConfigTokens.TokenNames.Keybindings ) as KeybindingsPage;

    /// <summary>The Boards page, when the current build has it.</summary>
    private BoardsPage? Boards => _pages.GetValueOrDefault( SettingNames.Boards ) as BoardsPage;

    /// <summary>The colours of the style library's palettes, which the Colour profiles page offers.</summary>
    private IEnumerable<string> PaletteColors( ) => _session.Styles.Library.Palettes.SelectMany( palette => palette.Colors ).Select( color => color.ToHex( ) );
}
