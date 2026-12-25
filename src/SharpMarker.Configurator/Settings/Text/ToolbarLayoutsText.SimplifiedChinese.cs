using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class ToolbarLayoutsText
{
    public static ToolbarLayoutsText SimplifiedChinese { get; } = new( )
    {
        Title = "各布局中的显示项目",
        Note = "点击名称可设置其在所有布局中的显示状态。叠层中工具栏的更多菜单 › 设置和自定义项目…也会显示此表格。",
        Presets = "显示预设",
        QuickColors = "快捷颜色",
        History = "历史",
        ShortcutHints = "快捷键",
        UseIcons = "图标",
        Items = "工具栏项目",
        Shapes = "形状",
        ItemsAlias = "可见项目",
        Description = "选择简单、常规和高级布局中显示的工具栏设置，每个布局各有一个复选框。",
        ShowAll = "全部显示",
        RestoreOrder = "恢复内置顺序",
        NoTools = "没有工具。",
        BuiltInOrder = "内置顺序",
        DefaultHidden = "无隐藏项目",
        NoneHidden = "没有隐藏项目",
        SeveralHidden = "在多个布局中隐藏",
        Absent = "—",
        TurnOn = "在所有布局中开启",
        TurnOff = "在所有布局中关闭",
        Current = "当前",
        ToolsGroup = "工具",
        HistoryGroup = "历史",
        WindowGroup = "窗口",
        InLayoutFormat = "{1} 布局中的 {0}",
        EveryLayoutFormat = "所有布局中的 {0}",
        NotInLayoutFormat = "{1} 布局中没有 {0}",
        HiddenInFormat = "{1} 布局中隐藏了 {0} 项",
        UnknownItemsFormat = "文件中已保留以下标识，但没有对应的工具栏项目：{0}",
        SearchLabelFormat = "{0} — 各布局中的显示项目",
        LayoutWordsFormat = "{0} 布局",
        Settings = new Dictionary<ToolbarLayoutSetting, string>
        {
            [ToolbarLayoutSetting.Presets] = "显示预设",
            [ToolbarLayoutSetting.QuickColors] = "快捷颜色",
            [ToolbarLayoutSetting.History] = "历史",
            [ToolbarLayoutSetting.ShortcutHints] = "快捷键",
            [ToolbarLayoutSetting.UseIcons] = "图标"
        }.ToFrozenDictionary( ),
        Groups = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [ToolbarCatalog.ToolsId] = "工具",
            [ToolbarCatalog.HistoryId] = "历史",
            [ToolbarCatalog.WindowId] = "窗口"
        }.ToFrozenDictionary( StringComparer.Ordinal )
    };
}
