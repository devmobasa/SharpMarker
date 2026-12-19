using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCommandPanelText : CommandPanelText
{
    public SimplifiedChineseCommandPanelText( Func<string, string>? transform = null )
        : base( transform, ResultGroupCaptions, TouchCaptions, FormattingCaptions, MonitorCaptions, PasteCaptions, MarkdownCaptions,
            MarkdownExportCaptions, ListCaptions )
    {
        transform ??= static value => value;
        NoMatches = transform( "无匹配命令，尝试减少词语" );
        _filter = transform( "筛选：{0}" );
        _escapeCloseScroll = transform( "{0} / Escape 关闭 · ↑↓ 滚动" );
        CloseTheCommandPaletteFirst = transform( "先关闭命令面板" );
        Drawing = transform( "绘图" );
        Actions = transform( "操作" );
        Navigation = transform( "导航" );
        SearchCommands = transform( "搜索命令…" );
        QuickHelp = transform( "快速帮助" );
        KeyboardHelp = transform( "键盘帮助" );
        UsefulKeys = transform( "常用按键" );
        TypeToFilter = transform( "输入以筛选" );
        NoShortcutsMatchEnterSearches = transform( "无匹配快捷键 · Enter 搜索所有命令 · Backspace" );
        TypeToFilterScrollF1EscapeClose = transform( "输入以筛选 · ↑↓ 滚动 · F1 / Escape 关闭" );
        NotBound = transform( "未绑定" );
        Recent = transform( "最近" );
        IncludeNewMonitors = transform( "包含新显示器" );
        IncludeNewMonitorsHelp = transform( "连接期间加入共享画布" );
        RecentPages = transform( "最近页面" );
        CloseMatches = transform( "相近结果" );
    }

    public override string CloseTheCommandPaletteFirst { get; }

    public override string Drawing { get; }

    public override string Actions { get; }

    public override string Navigation { get; }

    public override string SearchCommands { get; }

    public override string RunKey => "执行 Enter";

    public override string ChooseKey => "选择 Enter";

    public override string RebindKey => "更改快捷键 Ctrl+Enter";

    public override string BackKey => "返回 Esc";

    public override string CloseKey => "关闭 Esc";

    public override string NoCurrentValue => "无";

    public override string RunAction => "执行";

    public override string ChooseAction => "选择";

    public override string RebindAction => "更改快捷键";

    public override string BackAction => "返回";

    public override string CloseAction => "关闭";

    public override string ShowSettingAction => "在设置中显示";

    public override string SearchSettings( string query ) => $"在设置中搜索“{query}”";

    public override string SearchShortcuts( string query ) => $"搜索快捷键“{query}”";

    public override string ShowAllCommands => "显示所有命令";

    public override string PressKey => "按下按键或组合键……";

    public override string CompositorShortcutHint => "系统可能截获快捷键。使用 Hyprland 时，请在设置 › 快捷键中检查。";

    public override string UnboundKey => "没有命令使用此快捷键";

    public override string NoLastNotice => "没有可重新显示的通知";

    public override string DefaultBinding => "默认";

    public override string ConfiguredBinding => $"来自 {PathNames.ConfigJson}";

    public override string BindingConflicts( string source, IEnumerable<string> commands ) =>
        JoinHints( source, $"与{string.Join( "、", commands )}冲突" );

    public override string QuickHelp { get; }

    public override string KeyboardHelp { get; }

    public override string UsefulKeys { get; }

    public override string TypeToFilter { get; }

    public override string NoShortcutsMatchEnterSearches { get; }

    public override string TypeToFilterScrollF1EscapeClose { get; }

    public override string LandingName( SharpMarker.Config.PaletteLandingStyle? style ) => style switch
    {
        SharpMarker.Config.PaletteLandingStyle.Classic => "经典",
        SharpMarker.Config.PaletteLandingStyle.Rocket => "火箭",
        SharpMarker.Config.PaletteLandingStyle.BigRockets => "大型火箭",
        _ => "关"
    };


    public override string NotBound { get; }

    public override string Recent { get; }

    public override string IncludeNewMonitors { get; }

    public override string IncludeNewMonitorsHelp { get; }

    public override string RecentPages { get; }

    public override string CloseMatches { get; }
}
