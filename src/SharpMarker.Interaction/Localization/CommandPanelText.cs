namespace SharpMarker.Interaction.Localization;

/// <summary>The command palette and Help: headings, hints and empty states.</summary>
public abstract partial class CommandPanelText
{
    public abstract string CloseTheCommandPaletteFirst { get; }

    public abstract string Drawing { get; }

    public abstract string Actions { get; }

    public abstract string Navigation { get; }

    public abstract string SearchCommands { get; }

    public abstract string PaletteKeysHint { get; }

    public abstract string EnterToRunEscapeToClose { get; }

    public abstract string QuickHelp { get; }

    public abstract string KeyboardHelp { get; }

    public abstract string UsefulKeys { get; }

    public abstract string TypeToFilter { get; }

    public abstract string NoShortcutsMatchEnterSearches { get; }

    public abstract string TypeToFilterScrollF1EscapeClose { get; }

    /// <summary>A row of Palette landing; no style is the row that turns the landing off.</summary>
    public abstract string LandingName( SharpMarker.Config.PaletteLandingStyle? style );

    public abstract string NotBound { get; }

    public abstract string Recent { get; }

    public abstract string IncludeNewMonitors { get; }

    public abstract string IncludeNewMonitorsHelp { get; }

    public abstract string RecentPages { get; }

    /// <summary>The heading of the commands a query nearly names, shown when nothing else matches it.</summary>
    public abstract string CloseMatches { get; }
}
