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
        PaletteKeysHint = transform( "Enter to run · Ctrl+E change shortcut · Ctrl+R reset · Escape to close" );
        EnterToRunEscapeToClose = transform( "Enter to run · Escape to close" );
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

    public override string PaletteKeysHint { get; }

    public override string EnterToRunEscapeToClose { get; }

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
