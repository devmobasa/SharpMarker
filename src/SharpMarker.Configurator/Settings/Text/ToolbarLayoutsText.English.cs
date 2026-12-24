using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class ToolbarLayoutsText
{
    public static ToolbarLayoutsText English { get; } = new( )
    {
        Title = "Shown in each layout",
        Note = "Click a name to set it in every layout. In the overlay, the toolbar's More menu › Settings and " +
               "Customize items… show the same grid.",
        Presets = "Show presets",
        QuickColors = "Quick colours",
        History = "History",
        ShortcutHints = "Shortcut keys",
        UseIcons = "Icons",
        Items = "Toolbar items",
        Shapes = "Shapes",
        ItemsAlias = "Visible items",
        Description = "Choose which toolbar settings Simple, Regular and Advanced show, one check box for each layout.",
        ShowAll = "Show all",
        RestoreOrder = "Restore built-in order",
        NoTools = "No tools.",
        BuiltInOrder = "built-in order",
        DefaultHidden = "none hidden",
        NoneHidden = "None hidden",
        SeveralHidden = "Hidden in several layouts",
        Absent = "—",
        TurnOn = "Turn on in every layout",
        TurnOff = "Turn off in every layout",
        Current = "current",
        ToolsGroup = "Tools",
        HistoryGroup = "History",
        WindowGroup = "Window",
        InLayoutFormat = "{0} in {1}",
        EveryLayoutFormat = "{0} in every layout",
        NotInLayoutFormat = "{0} is not in {1}",
        HiddenInFormat = "{0} hidden in {1}",
        UnknownItemsFormat = "Kept in the file, though no toolbar item has them: {0}",
        SearchLabelFormat = "{0} — shown in each layout",
        LayoutWordsFormat = "{0} layout",
        Settings = new Dictionary<ToolbarLayoutSetting, string>
        {
            [ToolbarLayoutSetting.Presets] = "Show presets",
            [ToolbarLayoutSetting.QuickColors] = "Quick colours",
            [ToolbarLayoutSetting.History] = "History",
            [ToolbarLayoutSetting.ShortcutHints] = "Shortcut keys",
            [ToolbarLayoutSetting.UseIcons] = "Icons"
        }.ToFrozenDictionary( ),
        Groups = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [ToolbarCatalog.ToolsId] = "Tools",
            [ToolbarCatalog.HistoryId] = "History",
            [ToolbarCatalog.WindowId] = "Window"
        }.ToFrozenDictionary( StringComparer.Ordinal )
    };
}
