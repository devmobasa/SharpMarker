using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// The cards of their own that some generated pages carry among their rows: the Overlay page's Monitors card, the Toolbar page's grids
/// and the Session page's saved sessions. Each card is its own class; the window makes it for the page and hands it the edit paths.
/// </summary>
public sealed partial class EditorWindow
{
    private readonly MonitorSettingsState _monitors = new( );

    internal MonitorSettingsState MonitorSettings => _monitors;

    /// <summary>The Toolbar page's grids of the current build, made when the page first asks for them.</summary>
    private ToolbarCards? _toolbar;

    private SavedSessionsCard? _savedSessionsCard;

    private ToolbarCards Toolbar => _toolbar ??= new ToolbarCards( _text, ( ) => _session.Document.Config.Toolbar, EditToolbarConfig, EditToolbar );

    /// <summary>What follows a card of a generated page where the card went: the Monitors card follows the Overlay page's monitors settings.</summary>
    private void AddAfterCard( string section, string group, StackPanel target )
    {
        if ( !_platform.WindowsPreview && section == ConfiguratorSections.Overlay && group == StructureNames.Monitors )
        {
            AddMonitorsCard( target );
        }
    }

    /// <summary>
    /// What follows a generated page's cards: the Interface page's notes on the language, the Toolbar page's layouts card on its Appearance
    /// tab, and the Session page's saved sessions.
    /// </summary>
    private void AddBelowCards( string section, StackPanel page, Func<string, StackPanel> targetOf )
    {
        if ( section == UiLanguageNames.Section )
        {
            page.Children.Add( SettingsLayout.Note( _text.Interface.OverrideExplanation ) );
            var overridden = UiLanguages.CanonicalSetting( _languageEnvironment.Override );
            if ( overridden is not null )
            {
                page.Children.Add( SettingsLayout.Note( _text.Interface.ActiveOverride( overridden ) ) );
            }
        }

        if ( section == ToolbarLayoutSettings.Section )
        {
            Toolbar.AddLayoutsCard( targetOf( StructureNames.Appearance ) );
        }

        if ( section == SettingNames.Session )
        {
            AddSavedSessionsCard( page );
        }
    }

    /// <summary>The Overlay page's Monitors card, below its monitors settings.</summary>
    private void AddMonitorsCard( StackPanel page )
    {
        _monitors.AddTo( page, _session.Document, RefreshAfterEdit, _text.Editor );
    }

    /// <summary>
    /// The Session page's Saved sessions card, below its settings, when the window was given the recent list to show. The window keeps one
    /// card across rebuilds, as it keeps the shortcut actions: the card runs one action at a time, and a rebuild during a Move or a Clear
    /// must not put an idle card beside it that starts reading the list while the action runs.
    /// </summary>
    private void AddSavedSessionsCard( StackPanel page )
    {
        if ( _savedSessions is not { } source )
        {
            return;
        }

        _savedSessionsCard ??= new SavedSessionsCard( source, _text.SavedSessions, ( ) => _session.Document.SavedConfig );
        _savedSessionsCard.Retext( _text.SavedSessions );
        _savedSessionsCard.AddTo( page );
    }
}
