using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

/// <summary>The command palette and Help: headings, hints and empty states.</summary>
public sealed partial class CommandPanelText
{
    /// <summary>The heading of each group of palette results.</summary>
    public required IReadOnlyDictionary<PaletteKind, string> ResultGroups { get; init; }

    public required IReadOnlyDictionary<TouchHelpKey, string> Touch { get; init; }

    public required IReadOnlyDictionary<TextFormattingKey, string> Formatting { get; init; }

    public required IReadOnlyDictionary<MonitorSwitchTextKey, string> MonitorSwitches { get; init; }

    public required IReadOnlyDictionary<CanvasPasteTextKey, string> Paste { get; init; }

    public required IReadOnlyDictionary<MarkdownTextKey, string> Markdown { get; init; }

    public required IReadOnlyDictionary<MarkdownExportTextKey, string> MarkdownExport { get; init; }

    public required IReadOnlyDictionary<TextListKey, string> Lists { get; init; }

    public required string NoMatches { get; init; }

    public required string FilterFormat { get; init; }

    public required string EscapeCloseScrollFormat { get; init; }

    public required string CloseTheCommandPaletteFirst { get; init; }

    public required string Drawing { get; init; }

    public required string Actions { get; init; }

    public required string Navigation { get; init; }

    public required string SearchCommands { get; init; }

    public required string RunKey { get; init; }

    public required string ChooseKey { get; init; }

    public required string RebindKey { get; init; }

    public required string BackKey { get; init; }

    public required string CloseKey { get; init; }

    public required string NoCurrentValue { get; init; }

    /// <summary>The footer's action names, each shown beside its key in a keycap.</summary>
    public required string RunAction { get; init; }

    public required string ChooseAction { get; init; }

    public required string RebindAction { get; init; }

    public required string BackAction { get; init; }

    public required string CloseAction { get; init; }

    public required string ShowSettingAction { get; init; }

    public required string SearchSettingsFormat { get; init; }

    public required string SearchShortcutsFormat { get; init; }

    public required string ShowAllCommands { get; init; }

    public required string PressKey { get; init; }

    public required string CompositorShortcutHint { get; init; }

    public required string UnboundKey { get; init; }

    public required string NoLastNotice { get; init; }

    public required string DefaultBinding { get; init; }

    public required string ConfiguredBinding { get; init; }

    public required string ConflictsFormat { get; init; }

    public required string CommandListSeparator { get; init; }

    public required string QuickHelp { get; init; }

    public required string KeyboardHelp { get; init; }

    public required string UsefulKeys { get; init; }

    public required string TypeToFilter { get; init; }

    public required string NoShortcutsMatchEnterSearches { get; init; }

    public required string TypeToFilterScrollF1EscapeClose { get; init; }

    public required string LandingClassic { get; init; }

    public required string LandingRocket { get; init; }

    public required string LandingBigRockets { get; init; }

    public required string LandingOff { get; init; }

    public required string NotBound { get; init; }

    public required string Recent { get; init; }

    public required string IncludeNewMonitors { get; init; }

    public required string IncludeNewMonitorsHelp { get; init; }

    public required string RecentPages { get; init; }

    /// <summary>The heading of the commands a query nearly names, shown when nothing else matches it.</summary>
    public required string CloseMatches { get; init; }

    public required string ColourLabelFormat { get; init; }

    public required string Choose { get; init; }

    public required string ShowSetting { get; init; }

    public required string AllResultsFormat { get; init; }

    public required string NewBoardFormat { get; init; }

    public required string NewSessionFormat { get; init; }

    public required string UseColourFormat { get; init; }

    public required string BoardPageFormat { get; init; }

    /// <summary>Where a page result lives: its board, and its place among that board's pages.</summary>
    public required string PageOnBoardFormat { get; init; }

    public required string ThemeLight { get; init; }

    public required string ThemeDark { get; init; }

    public required string ThemeAuto { get; init; }

    /// <summary>The row of Interface language that follows the desktop.</summary>
    public required string AutomaticLanguage { get; init; }

    public required string ProfilePrint { get; init; }

    public required string ProfileHighContrast { get; init; }

    public required string ProfileNormal { get; init; }

    public required string Suggested { get; init; }

    public required string AllCommands { get; init; }

    public required string ShortcutYoursFormat { get; init; }

    public required string ShortcutDefaultFormat { get; init; }

    public required string SavedTimeFormat { get; init; }

    public required string VersionAvailableFormat { get; init; }

    public required string UpToDateFormat { get; init; }

    internal static string JoinHints( string first, string second ) => $"{first} · {second}";

    public string Filter( string query ) => string.Format( CultureInfo.InvariantCulture, FilterFormat, query );

    public string EscapeCloseScroll( string value ) => string.Format( CultureInfo.InvariantCulture, EscapeCloseScrollFormat, value );

    public string SearchSettings( string query ) => string.Format( CultureInfo.InvariantCulture, SearchSettingsFormat, query );

    public string SearchShortcuts( string query ) => string.Format( CultureInfo.InvariantCulture, SearchShortcutsFormat, query );

    public string BindingConflicts( string source, IEnumerable<string> commands ) =>
        JoinHints( source, string.Format( CultureInfo.InvariantCulture, ConflictsFormat, string.Join( CommandListSeparator, commands ) ) );

    /// <summary>A row of Palette landing; no style is the row that turns the landing off.</summary>
    public string LandingName( PaletteLandingStyle? style ) => style switch
    {
        PaletteLandingStyle.Classic => LandingClassic,
        PaletteLandingStyle.Rocket => LandingRocket,
        PaletteLandingStyle.BigRockets => LandingBigRockets,
        _ => LandingOff
    };

    public string ColourLabel( string name, string hex ) => string.Format( CultureInfo.InvariantCulture, ColourLabelFormat, name, hex );

    public string AllResults( int count, string group ) => string.Format( CultureInfo.InvariantCulture, AllResultsFormat, count, group.ToLowerInvariant( ) );

    public string NewBoard( string name ) => string.Format( CultureInfo.InvariantCulture, NewBoardFormat, name );

    public string NewSession( string name ) => string.Format( CultureInfo.InvariantCulture, NewSessionFormat, name );

    public string UseColour( string hex ) => string.Format( CultureInfo.InvariantCulture, UseColourFormat, hex );

    public string BoardPage( int board, int page ) => string.Format( CultureInfo.InvariantCulture, BoardPageFormat, board, page );

    public string PageOnBoard( string board, string page ) => string.Format( CultureInfo.InvariantCulture, PageOnBoardFormat, board, page );

    public string ThemeName( UiTheme theme ) => theme switch
    {
        UiTheme.Light => ThemeLight,
        UiTheme.Dark => ThemeDark,
        _ => ThemeAuto
    };

    public string ProfileCaption( ColorProfile profile ) => profile switch
    {
        ColorProfile.Print => ProfilePrint,
        ColorProfile.HighContrast => ProfileHighContrast,
        _ => ProfileNormal
    };

    public string ShortcutChip( string key, bool yours ) =>
        string.Format( CultureInfo.InvariantCulture, yours ? ShortcutYoursFormat : ShortcutDefaultFormat, key );

    public string SavedTime( DateTimeOffset saved ) => string.Format( CultureInfo.InvariantCulture, SavedTimeFormat, saved.ToLocalTime( ) );

    public string VersionAvailable( string version ) => string.Format( CultureInfo.InvariantCulture, VersionAvailableFormat, version );

    public string UpToDate( int hours ) => string.Format( CultureInfo.InvariantCulture, UpToDateFormat, hours );
}
