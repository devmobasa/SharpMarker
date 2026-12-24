using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Localization;

public sealed partial class TourText
{
    public static TourText SimplifiedChinese { get; } = new( )
    {
        TitleCaptions = new Dictionary<TourStepId, string>
        {
            [TourStepId.DrawAndUndo] = "绘制后撤销",
            [TourStepId.ColourAndSize] = "颜色和大小",
            [TourStepId.Menus] = "指针处的菜单",
            [TourStepId.FindAnything] = "查找命令",
            [TourStepId.HideAndComeBack] = "隐藏后返回"
        }.ToFrozenDictionary( ),
        GoalCaptions = new Dictionary<TourGoal, string>
        {
            [TourGoal.Draw] = "画点什么",
            [TourGoal.Undo] = "撤销绘图",
            [TourGoal.Color] = "更改颜色",
            [TourGoal.Size] = "更改大小",
            [TourGoal.Menu] = "打开菜单",
            [TourGoal.Palette] = "打开命令面板",
            [TourGoal.Help] = "打开帮助",
            [TourGoal.Hide] = "隐藏叠层"
        }.ToFrozenDictionary( ),
        BodyCaptions = new Dictionary<TourStepId, string>
        {
            [TourStepId.Menus] = "右键打开菜单。在对象上右键可显示对象操作。中键打开工具和颜色的径向菜单。",
            [TourStepId.FindAnything] = "命令面板按名称查找命令，帮助列出所有按键。"
        }.ToFrozenDictionary( ),
        DiscoveryMessages = new Dictionary<DiscoveryTip, string>
        {
            [DiscoveryTip.Help] = "使用 {0} 查看全部快捷键。",
            [DiscoveryTip.CommandPalette] = "使用 {0} 搜索命令。",
            [DiscoveryTip.QuickAccess] = "试试快捷菜单：{0}。",
            [DiscoveryTip.StatusBar] = "点击状态栏的画板或页面部分，切换画板和页面。",
            [DiscoveryTip.CanvasPopover] = "从更多 (…) 打开画布，查看画板、页面、缩放和高级控件。",
            [DiscoveryTip.ZoomChip] = "使用缩放控件，或 {0}。",
            [DiscoveryTip.TouchGestures] = "双指捏合可缩放。",
            [DiscoveryTip.ToolbarHidden] = "使用 {0} 显示已隐藏的工具栏。"
        }.ToFrozenDictionary( ),
        PlainBody = "在工具栏或菜单中选择两者。",
        RedBodyFormat = "在工具栏或菜单中选择两者，或按 {0} 选红色。",
        SizeBodyFormat = "在工具栏或菜单中选择两者，按 {0} 或 {1} 调整大小。",
        BothBodyFormat = "在工具栏或菜单中选择两者，或按 {0} 选红色，按 {1} 或 {2} 调整大小。",
        DrawPlainBody = "在示例白板上标出错误，然后撤销标记。",
        DrawAndClearBodyFormat = "在示例白板上标出错误，然后撤销标记。{0} 清空全部绘图，撤销可恢复。",
        HideWithKeyBodyFormat = "按 Escape 隐藏叠层。按 {0} 再次打开并查看快捷键。",
        HidePlainBody = "按 Escape 隐藏叠层。要再次打开，请从应用启动器或托盘图标启动 Wayscriber。",
        PositionFormat = "导览 · {0}/{1}",
        TipFormat = "提示：{0} 执行 {1}",
        PaletteTipFormat = "提示：按 {0} 并输入 {1}",
        TouchTapUndo = "双指轻点可撤销。",
        Completed = "导览完成 · 可从命令面板重播导览",
        Skipped = "已跳过导览 · 可从命令面板重播导览",
        Finish = "完成",
        Next = "下一步",
        Back = "返回",
        ReadyTitle = "Wayscriber 已就绪",
        ReadyBody = "打开命令面板，查找更多工具。",
        ReadyAtLogin = "登录时，Wayscriber 会在后台启动。打开命令面板，查找更多工具。",
        ShowHideOverlay = "显示或隐藏叠层",
        Unbound = "无快捷键",
        TryAgain = "再试一次",
        SetupPosition = "首次运行",
        PermissionTitle = "屏幕录制 · 0/1 项",
        PermissionBody = "Wayscriber 为截图和绘图工具读取屏幕，并在这台 Mac 上处理图像。",
        PermissionAllow = "允许…",
        ImportTitle = "从 Wayscriber 0.9 导入",
        ImportCopied = "已复制导入说明。",
        ImportCopyCommand = "复制命令",
        ImportCopyPrompt = "复制请求",
        ImportSkip = "跳过导入",
        ImportPreviewFormat = "预览发现 {0} 项设置和 {1} 个绘图。保留源文件。请手动设置自定义白板和旧工具栏布局。",
        ImportPromptFormat = "请运行 {1} 预览 Wayscriber 0.9 导入，显示报告并等我确认后再运行 {0}。",
        IntegrationProgressFormat = "桌面集成 · 已完成 {0}/{1} 项",
        PracticeBoard = "示例白板",
        PracticeSample = "示例：4 + 3 = 8",
        ContinueHintFormat = "{0} · 空格",
        Skip = "跳过导览",
        GotIt = "知道了",
        BackgroundBody = "设置服务、桌面入口和快捷键。按 Y 立即安装服务和桌面入口。",
        IntegrationSetup = "设置…",
        BackgroundLater = "可稍后在设置 › 后台中设置后台模式。",
        BackgroundDaemonDisabled = "守护进程模式已禁用。请先在设置 › 守护进程中启用。",
        BackgroundSucceededFormat = "已启用后台模式，将于下次登录运行。服务文件：{0}",
        BackgroundFailedFormat = "无法启用后台模式：{0}"
    };
}
