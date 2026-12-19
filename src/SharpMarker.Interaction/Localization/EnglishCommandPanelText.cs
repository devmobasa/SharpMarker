using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishCommandPanelText : CommandPanelText
{
    public EnglishCommandPanelText( Func<string, string>? transform = null )
        : base( transform, ResultGroupCaptions, TouchCaptions, FormattingCaptions, MonitorCaptions, PasteCaptions, MarkdownCaptions,
            MarkdownExportCaptions, ListCaptions )
    {
        transform ??= static value => value;
        _discoveryTransform = transform;
        NoMatches = transform( "No commands match — try fewer words" );
        _filter = transform( "Filter: {0}" );
        _escapeCloseScroll = transform( "{0} / Escape Close · ↑↓ Scroll" );
        CloseTheCommandPaletteFirst = transform( "Close the command palette first" );
        Drawing = transform( "Drawing" );
        Actions = transform( "Actions" );
        Navigation = transform( "Navigation" );
        SearchCommands = transform( "Search commands…" );
        QuickHelp = transform( "Quick help" );
        KeyboardHelp = transform( "Keyboard help" );
        UsefulKeys = transform( "Useful keys" );
        TypeToFilter = transform( "Type to filter" );
        NoShortcutsMatchEnterSearches = transform( "No shortcuts match · Enter searches all commands · Backspace" );
        TypeToFilterScrollF1EscapeClose = transform( "Type to filter · ↑↓ Scroll · F1 / Escape Close" );
        NotBound = transform( "Not bound" );
        Recent = transform( "Recent" );
        IncludeNewMonitors = transform( "Include new monitors" );
        IncludeNewMonitorsHelp = transform( "Join the shared canvas while connected" );
        RecentPages = transform( "Recent pages" );
        CloseMatches = transform( "Close matches" );
    }

    public override string CloseTheCommandPaletteFirst { get; }

    public override string Drawing { get; }

    public override string Actions { get; }

    public override string Navigation { get; }

    public override string SearchCommands { get; }

    public override string RunKey => _discoveryTransform( "Run Enter" );

    public override string ChooseKey => _discoveryTransform( "Choose Enter" );

    public override string RebindKey => _discoveryTransform( "Rebind Ctrl+Enter" );

    public override string BackKey => _discoveryTransform( "Back Esc" );

    public override string CloseKey => _discoveryTransform( "Close Esc" );

    public override string NoCurrentValue => _discoveryTransform( "None" );

    public override string RunAction => _discoveryTransform( "Run" );

    public override string ChooseAction => _discoveryTransform( "Choose" );

    public override string RebindAction => _discoveryTransform( "Rebind" );

    public override string BackAction => _discoveryTransform( "Back" );

    public override string CloseAction => _discoveryTransform( "Close" );

    public override string ShowSettingAction => _discoveryTransform( "Show in Settings" );

    public override string SearchSettings( string query ) => FormatQuery( "Search Settings for “{0}”", query );

    public override string SearchShortcuts( string query ) => FormatQuery( "Search shortcuts for “{0}”", query );

    public override string ShowAllCommands => _discoveryTransform( "Show all commands" );

    public override string PressKey => _discoveryTransform( "Press a key or chord…" );

    public override string CompositorShortcutHint =>
        _discoveryTransform( "The system can intercept shortcuts. On Hyprland, check Settings › Keybindings." );

    public override string UnboundKey => _discoveryTransform( "No command uses this shortcut" );

    public override string NoLastNotice => _discoveryTransform( "No closed notice to show" );

    public override string DefaultBinding => _discoveryTransform( "Default" );

    public override string ConfiguredBinding => _discoveryTransform( $"From {PathNames.ConfigJson}" );

    public override string BindingConflicts( string source, IEnumerable<string> commands ) =>
        JoinHints( source, FormatQuery( "Conflicts with {0}", string.Join( ", ", commands ) ) );

    private string FormatQuery( string format, string query ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, _discoveryTransform( format ), query );

    public override string QuickHelp { get; }

    public override string KeyboardHelp { get; }

    public override string UsefulKeys { get; }

    public override string TypeToFilter { get; }

    public override string NoShortcutsMatchEnterSearches { get; }

    public override string TypeToFilterScrollF1EscapeClose { get; }

    public override string LandingName( SharpMarker.Config.PaletteLandingStyle? style ) => _discoveryTransform( style switch
    {
        SharpMarker.Config.PaletteLandingStyle.Classic => "Classic",
        SharpMarker.Config.PaletteLandingStyle.Rocket => "Rocket",
        SharpMarker.Config.PaletteLandingStyle.BigRockets => "Big rockets",
        _ => "Off"
    } );


    public override string NotBound { get; }

    public override string Recent { get; }

    public override string IncludeNewMonitors { get; }

    public override string IncludeNewMonitorsHelp { get; }

    public override string RecentPages { get; }

    public override string CloseMatches { get; }
}
