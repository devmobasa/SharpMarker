using System.Collections.Frozen;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Localization;

public sealed partial class CommandPanelText
{
    public static CommandPanelText SimplifiedChinese { get; } = new( )
    {
        ResultGroups = new Dictionary<PaletteKind, string>
        {
            [PaletteKind.Commands] = "命令",
            [PaletteKind.Selection] = "选区",
            [PaletteKind.Boards] = "画板",
            [PaletteKind.Pages] = "页面",
            [PaletteKind.Presets] = "预设",
            [PaletteKind.Stamps] = "印章",
            [PaletteKind.Colours] = "颜色",
            [PaletteKind.Sessions] = "会话",
            [PaletteKind.TextWeights] = "字重",
            [PaletteKind.Fonts] = "字体",
            [PaletteKind.Profiles] = "颜色配置",
            [PaletteKind.Templates] = "画板模板",
            [PaletteKind.Layouts] = "工具栏布局",
            [PaletteKind.Themes] = "界面主题",
            [PaletteKind.ZoomPositions] = "缩放标签片位置",
            [PaletteKind.StatusPositions] = "状态栏位置",
            [PaletteKind.HudPositions] = "输入提示位置",
            [PaletteKind.Landings] = "面板降落",
            [PaletteKind.Languages] = "界面语言",
            [PaletteKind.DrawingAreas] = "绘图范围"
        }.ToFrozenDictionary( ),
        Touch = new Dictionary<TouchHelpKey, string>
        {
            [TouchHelpKey.TouchpadPinch] = "触控板捏合",
            [TouchHelpKey.LongPress] = "长按",
            [TouchHelpKey.OpenMenu] = "打开菜单",
            [TouchHelpKey.Title] = "触摸",
            [TouchHelpKey.OneFinger] = "单指",
            [TouchHelpKey.DrawAndButtons] = "绘图和轻点按钮",
            [TouchHelpKey.MoveAndButtons] = "移动视图和轻点按钮",
            [TouchHelpKey.ButtonsOnly] = "轻点按钮",
            [TouchHelpKey.Pinch] = "双指捏合",
            [TouchHelpKey.Zoom] = "缩放",
            [TouchHelpKey.TwoFingerDrag] = "双指拖动",
            [TouchHelpKey.MoveViewOrBoard] = "移动视图；在画板上移动画板",
            [TouchHelpKey.TwoFingerTap] = "双指轻点",
            [TouchHelpKey.ThreeFingerTap] = "三指轻点",
            [TouchHelpKey.EnableGestures] = "在设置 › 绘图 › 数位板与触摸中开启双指手势，即可捏合缩放、移动和轻点。"
        }.ToFrozenDictionary( ),
        Formatting = new Dictionary<TextFormattingKey, string>
        {
            [TextFormattingKey.Light] = "细体",
            [TextFormattingKey.Regular] = "常规",
            [TextFormattingKey.Medium] = "中等",
            [TextFormattingKey.Semibold] = "半粗体",
            [TextFormattingKey.Bold] = "粗体",
            [TextFormattingKey.Black] = "特粗体",
            [TextFormattingKey.Title] = "文本",
            [TextFormattingKey.Keys] = "输入时 Ctrl+B / Ctrl+I",
            [TextFormattingKey.Action] = "粗体 / 斜体",
            [TextFormattingKey.WholeBox] = "样式应用于整个文本框。"
        }.ToFrozenDictionary( ),
        MonitorSwitches = new Dictionary<MonitorSwitchTextKey, string>
        {
            [MonitorSwitchTextKey.MultiMonitorOn] = "已允许切换显示器",
            [MonitorSwitchTextKey.MultiMonitorOff] = "已禁止切换显示器",
            [MonitorSwitchTextKey.SeveralMonitorsOnNextShow] = "跨所选显示器绘图 · 下次打开覆盖层时生效",
            [MonitorSwitchTextKey.SeveralMonitorsOffNextShow] = "一次在一个显示器上绘图 · 下次打开覆盖层时生效",
            [MonitorSwitchTextKey.PagePerMonitorOn] = "在每个显示器上分别选择页面",
            [MonitorSwitchTextKey.PagePerMonitorOff] = "跨显示器共用一个画布",
            [MonitorSwitchTextKey.PagePerMonitorPrerequisite] = " · 跨显示器绘图时生效",
            [MonitorSwitchTextKey.NeedsASecondMonitor] = "需要另一个显示器",
            [MonitorSwitchTextKey.OneMonitorAtATime] = "一次在一个显示器上绘图",
            [MonitorSwitchTextKey.AcrossSelectedMonitors] = "跨所选显示器绘图",
            [MonitorSwitchTextKey.AppliesNextTime] = "下次打开覆盖层时生效"
        }.ToFrozenDictionary( ),
        Paste = new Dictionary<CanvasPasteTextKey, string>
        {
            [CanvasPasteTextKey.Empty] = "剪贴板没有可粘贴的非空文本",
            [CanvasPasteTextKey.Unusable] = "无法粘贴剪贴板中的文本",
            [CanvasPasteTextKey.TextLimit] = "文本超过每个文本框 {0} 个字符的上限；未粘贴任何内容",
            [CanvasPasteTextKey.NoteLimit] = "粘贴为便签最多接受 {0} 张便签；未粘贴任何内容",
            [CanvasPasteTextKey.PasteHelp] = "粘贴对象、图像或纯文本；输入时粘贴到文本框中",
            [CanvasPasteTextKey.NotesHelp] = "每个非空行生成一张便签；移除列表标记，保留复选框状态"
        }.ToFrozenDictionary( ),
        Markdown = new Dictionary<MarkdownTextKey, string>
        {
            [MarkdownTextKey.Empty] = "没有可复制的文本",
            [MarkdownTextKey.CopiedOne] = "已将 {0} 个文本项复制为 Markdown",
            [MarkdownTextKey.CopiedMany] = "已将 {0} 个文本项复制为 Markdown",
            [MarkdownTextKey.Help] = "复制所选文本；未选择对象时复制整个页面。便签和通过箭头连接的编号标记转换为列表"
        }.ToFrozenDictionary( ),
        MarkdownExport = new Dictionary<MarkdownExportTextKey, string>
        {
            [MarkdownExportTextKey.PageLabel] = "第 {0} 页",
            [MarkdownExportTextKey.Saved] = "已将画板保存为 Markdown：{0}",
            [MarkdownExportTextKey.Failed] = "无法将画板保存为 Markdown：{0}",
            [MarkdownExportTextKey.DurabilityUnconfirmed] = "Markdown 文件夹已保存，但无法确认已持久写入：{0}",
            [MarkdownExportTextKey.Disabled] = "配置中已禁用 Markdown 导出。",
            [MarkdownExportTextKey.NamesExhausted] = "所有带编号的 Markdown 文件夹名称均已被占用",
            [MarkdownExportTextKey.CleanupFailed] = "无法删除未完成的 Markdown 文件：{0}",
            [MarkdownExportTextKey.Help] = "将每页的图片和文本保存到新文件夹；使用 PDF 图片设置；取消会删除未完成的文件"
        }.ToFrozenDictionary( ),
        Lists = new Dictionary<TextListKey, string>
        {
            [TextListKey.NoText] = "请选择文本框或便签以切换复选框",
            [TextListKey.TooLong] = "文本已接近字符上限，无法添加复选框",
            [TextListKey.TypingHelp] = "输入 - 或 * 后按空格生成项目符号，输入 [ ] 或 [x] 后按空格生成复选框。Ctrl+Z 恢复原始标记",
            [TextListKey.ContinuationHelp] = "Shift+Enter 继续列表，空项目则结束列表。Enter 完成文本。仅使用纯文本，不支持悬挂缩进或点击勾选",
            [TextListKey.ToggleHelp] = "切换光标所在行的复选框；选中文本框或便签时，按对象统一切换所有复选框，无复选框时为每个非空行添加复选框"
        }.ToFrozenDictionary( ),
        NoMatches = "无匹配命令，尝试减少词语",
        FilterFormat = "筛选：{0}",
        EscapeCloseScrollFormat = "{0} / Esc 关闭 · ↑↓ 滚动",
        CloseTheCommandPaletteFirst = "先关闭命令面板",
        Drawing = "绘图",
        Actions = "操作",
        Navigation = "导航",
        SearchCommands = "搜索命令…",
        RunKey = "执行 Enter",
        ChooseKey = "选择 Enter",
        RebindKey = "更改快捷键 Ctrl+Enter",
        BackKey = "返回 Esc",
        CloseKey = "关闭 Esc",
        NoCurrentValue = "无",
        RunAction = "执行",
        ChooseAction = "选择",
        RebindAction = "更改快捷键",
        BackAction = "返回",
        CloseAction = "关闭",
        ShowSettingAction = "在设置中显示",
        SearchSettingsFormat = "在设置中搜索“{0}”",
        SearchShortcutsFormat = "搜索快捷键“{0}”",
        ShowAllCommands = "显示所有命令",
        PressKey = "按下按键或组合键……",
        CompositorShortcutHint = "系统可能截获快捷键。使用 Hyprland 时，请在设置 › 快捷键中检查。",
        UnboundKey = "没有命令使用此快捷键",
        NoLastNotice = "没有可重新显示的通知",
        DefaultBinding = "默认",
        ConfiguredBinding = $"来自 {PathNames.ConfigJson}",
        ConflictsFormat = "与{0}冲突",
        CommandListSeparator = "、",
        QuickHelp = "快速帮助",
        KeyboardHelp = "键盘帮助",
        UsefulKeys = "常用按键",
        TypeToFilter = "输入以筛选",
        NoShortcutsMatchEnterSearches = "无匹配快捷键 · Enter 搜索所有命令 · Backspace",
        TypeToFilterScrollF1EscapeClose = "输入以筛选 · ↑↓ 滚动 · F1 / Esc 关闭",
        LandingClassic = "经典",
        LandingRocket = "火箭",
        LandingBigRockets = "大型火箭",
        LandingOff = "关",
        NotBound = "未绑定",
        Recent = "最近",
        IncludeNewMonitors = "包含新显示器",
        IncludeNewMonitorsHelp = "连接期间加入共享画布",
        RecentPages = "最近页面",
        CloseMatches = "相近结果",
        ColourLabelFormat = "{0} · {1}",
        Choose = "选择…",
        ShowSetting = "Ctrl+, 在设置中显示",
        AllResultsFormat = "全部 {0} 个{1} ›",
        NewBoardFormat = "新建画板“{0}”",
        NewSessionFormat = "新建会话“{0}”",
        UseColourFormat = "使用 {0}",
        BoardPageFormat = "画板 {0} · 页面 {1}",
        PageOnBoardFormat = "{0} › {1}",
        ThemeLight = "浅色",
        ThemeDark = "深色",
        ThemeAuto = "自动",
        AutomaticLanguage = "自动",
        ProfilePrint = "打印",
        ProfileHighContrast = "高对比度",
        ProfileNormal = "常规",
        Suggested = "建议",
        AllCommands = "所有命令",
        ShortcutYoursFormat = "{0} · 自定",
        ShortcutDefaultFormat = "{0} · 默认",
        SavedTimeFormat = "已保存 {0:HH:mm}",
        VersionAvailableFormat = "版本 {0} 可用",
        UpToDateFormat = "已是最新版本 · {0} 小时前"
    };
}
