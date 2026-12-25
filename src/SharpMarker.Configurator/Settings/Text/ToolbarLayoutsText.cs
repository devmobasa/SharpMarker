using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// Selected text for the ToolbarLayouts controls and their feedback, with one instance for each language. A property whose name ends in
/// <c>Format</c> is a pattern that only the methods of this class fill in.
/// </summary>
public sealed partial class ToolbarLayoutsText
{
    public required IReadOnlyDictionary<ToolbarLayoutSetting, string> Settings { get; init; }

    public required IReadOnlyDictionary<string, string> Groups { get; init; }

    public required string Title { get; init; }

    public required string Note { get; init; }

    public required string Presets { get; init; }

    public required string QuickColors { get; init; }

    public required string History { get; init; }

    public required string ShortcutHints { get; init; }

    public required string UseIcons { get; init; }

    public required string Items { get; init; }

    public required string Shapes { get; init; }

    public required string ItemsAlias { get; init; }

    public required string Description { get; init; }

    public required string ShowAll { get; init; }

    public required string RestoreOrder { get; init; }

    public required string NoTools { get; init; }

    public required string BuiltInOrder { get; init; }

    public required string DefaultHidden { get; init; }

    public required string NoneHidden { get; init; }

    public required string SeveralHidden { get; init; }

    public required string Absent { get; init; }

    public required string TurnOn { get; init; }

    public required string TurnOff { get; init; }

    public required string Current { get; init; }

    public required string ToolsGroup { get; init; }

    public required string HistoryGroup { get; init; }

    public required string WindowGroup { get; init; }

    public required string InLayoutFormat { get; init; }

    public required string EveryLayoutFormat { get; init; }

    public required string NotInLayoutFormat { get; init; }

    public required string HiddenInFormat { get; init; }

    public required string UnknownItemsFormat { get; init; }

    public required string SearchLabelFormat { get; init; }

    public required string LayoutWordsFormat { get; init; }

    public string InLayout( string label, string layout ) => string.Format( CultureInfo.InvariantCulture, InLayoutFormat, label, layout );

    public string EveryLayout( string label ) => string.Format( CultureInfo.InvariantCulture, EveryLayoutFormat, label );

    public string NotInLayout( string label, string layout ) => string.Format( CultureInfo.InvariantCulture, NotInLayoutFormat, label, layout );

    public string HiddenIn( int count, string layout ) => string.Format( CultureInfo.InvariantCulture, HiddenInFormat, count, layout );

    public string UnknownItems( string ids ) => string.Format( CultureInfo.InvariantCulture, UnknownItemsFormat, ids );

    public string SearchLabel( string label ) => string.Format( CultureInfo.InvariantCulture, SearchLabelFormat, label );

    public string LayoutWords( string layout ) => string.Format( CultureInfo.InvariantCulture, LayoutWordsFormat, layout );
}
