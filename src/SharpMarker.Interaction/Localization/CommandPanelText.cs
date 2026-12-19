using System.Collections.Concurrent;

namespace SharpMarker.Interaction.Localization;

/// <summary>The command palette and Help: headings, hints and empty states.</summary>
public abstract partial class CommandPanelText
{
    private const int MaximumFooterHintPairs = 64;

    private readonly ConcurrentDictionary<(string First, string Second), string> _footerHints = new( );

    public abstract string CloseTheCommandPaletteFirst { get; }

    public abstract string Drawing { get; }

    public abstract string Actions { get; }

    public abstract string Navigation { get; }

    public abstract string SearchCommands { get; }

    public abstract string RunKey { get; }

    public abstract string ChooseKey { get; }

    public abstract string RebindKey { get; }

    public abstract string BackKey { get; }

    public abstract string CloseKey { get; }

    public abstract string NoCurrentValue { get; }

    /// <summary>The footer's action names, each shown beside its key in a keycap.</summary>
    public abstract string RunAction { get; }

    public abstract string ChooseAction { get; }

    public abstract string RebindAction { get; }

    public abstract string BackAction { get; }

    public abstract string CloseAction { get; }

    public abstract string ShowSettingAction { get; }

    internal static string JoinHints( string first, string second ) => $"{first} · {second}";

    internal string JoinFooterHints( string first, string second )
    {
        var pair = (first, second);
        if ( _footerHints.TryGetValue( pair, out var footer ) )
        {
            return footer;
        }

        if ( _footerHints.Count >= MaximumFooterHintPairs )
        {
            _footerHints.Clear( );
        }

        return _footerHints.GetOrAdd( pair, static hints => JoinHints( hints.First, hints.Second ) );
    }

    public abstract string SearchSettings( string query );

    public abstract string SearchShortcuts( string query );

    public abstract string ShowAllCommands { get; }

    public abstract string PressKey { get; }

    public abstract string CompositorShortcutHint { get; }

    public abstract string UnboundKey { get; }

    public abstract string NoLastNotice { get; }

    public abstract string DefaultBinding { get; }

    public abstract string ConfiguredBinding { get; }

    public abstract string BindingConflicts( string source, IEnumerable<string> commands );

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
