using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>The immutable Simplified Chinese ToolbarLayouts catalogue.</summary>
public sealed class SimplifiedChineseToolbarLayoutsText : ToolbarLayoutsText
{
    public override string Title => "各布局中的显示项目";

    public override string Note => "点击名称可设置其在所有布局中的显示状态。叠层中工具栏的更多菜单 › 设置和自定义项目…也会显示此表格。";

    public override string Presets => "显示预设";

    public override string QuickColors => "快捷颜色";

    public override string History => "历史";

    public override string ShortcutHints => "快捷键";

    public override string UseIcons => "图标";

    public override string Items => "工具栏项目";

    public override string Shapes => "形状";

    public override string ItemsAlias => "可见项目";

    public override string Description => "选择简单、常规和高级布局中显示的工具栏设置，每个布局各有一个复选框。";

    public override string ShowAll => "全部显示";

    public override string RestoreOrder => "恢复内置顺序";

    public override string NoTools => "没有工具。";

    public override string BuiltInOrder => "内置顺序";

    public override string DefaultHidden => "无隐藏项目";

    public override string NoneHidden => "没有隐藏项目";

    public override string SeveralHidden => "在多个布局中隐藏";

    public override string Absent => "—";

    public override string TurnOn => "在所有布局中开启";

    public override string TurnOff => "在所有布局中关闭";

    public override string Current => "当前";

    public override string ToolsGroup => "工具";

    public override string HistoryGroup => "历史";

    public override string WindowGroup => "窗口";

    public override IReadOnlyDictionary<ToolbarLayoutSetting, string> Settings { get; } = new Dictionary<ToolbarLayoutSetting, string>
    {
        [ToolbarLayoutSetting.Presets] = "显示预设",
        [ToolbarLayoutSetting.QuickColors] = "快捷颜色",
        [ToolbarLayoutSetting.History] = "历史",
        [ToolbarLayoutSetting.ShortcutHints] = "快捷键",
        [ToolbarLayoutSetting.UseIcons] = "图标"
    }.ToFrozenDictionary( );

    public override IReadOnlyDictionary<string, string> Groups { get; } = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [ToolbarCatalog.ToolsId] = "工具",
        [ToolbarCatalog.HistoryId] = "历史",
        [ToolbarCatalog.WindowId] = "窗口"
    }.ToFrozenDictionary( StringComparer.Ordinal );

    public override string InLayout( string label, string layout ) => $"{layout} 布局中的 {label}";

    public override string EveryLayout( string label ) => $"所有布局中的 {label}";

    public override string NotInLayout( string label, string layout ) => $"{layout} 布局中没有 {label}";

    public override string HiddenIn( int count, string layout ) => FormattableString.Invariant( $"{layout} 布局中隐藏了 {count} 项" );

    public override string UnknownItems( string ids ) => $"文件中已保留以下标识，但没有对应的工具栏项目：{ids}";

    public override string SearchLabel( string label ) => $"{label} — 各布局中的显示项目";

    public override string LayoutWords( string layout ) => $"{layout} 布局";
}
