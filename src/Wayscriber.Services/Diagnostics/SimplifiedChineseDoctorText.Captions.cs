using Wayscriber.Services.Integration;

namespace Wayscriber.Services.Diagnostics;

public sealed partial class SimplifiedChineseDoctorText : DoctorText
{
    private static readonly Dictionary<DoctorSectionId, string> SectionCaptions = new( )
    {
        [DoctorSectionId.Performance] = "性能",
        [DoctorSectionId.CommandsReceived] = "收到的命令",
        [DoctorSectionId.Build] = "构建",
        [DoctorSectionId.Desktop] = "桌面",
        [DoctorSectionId.Wayland] = "Wayland 协议",
        [DoctorSectionId.Portals] = "桌面门户",
        [DoctorSectionId.Tools] = "外部工具",
        [DoctorSectionId.Background] = "后台",
        [DoctorSectionId.HyprlandKeys] = "Hyprland 先占用的按键",
        [DoctorSectionId.Files] = "文件",
        [DoctorSectionId.Language] = "语言"
    };

    private static readonly Dictionary<DoctorLabel, string> LabelCaptions = new( )
    {
        [DoctorLabel.FrameNow] = "当前（p95）",
        [DoctorLabel.PerformanceUnavailable] = "性能诊断不可用；后台服务可能已停止或版本较旧。",
        [DoctorLabel.FrameMean] = "平均（活动秒，p95）",
        [DoctorLabel.FramePeak] = "峰值（最大）",
        [DoctorLabel.FrameBudget] = "刷新率预算",
        [DoctorLabel.ProcessReady] = "进程启动 → 就绪",
        [DoctorLabel.HideShown] = "隐藏 → 首次显示帧",
        [DoctorLabel.FrameActivity] = "仅在内容变化时绘制帧。",
        [DoctorLabel.Version] = "版本",
        [DoctorLabel.Commit] = "提交",
        [DoctorLabel.RuntimeIdentifier] = "平台",
        [DoctorLabel.NativeAot] = "原生 AOT",
        [DoctorLabel.Runtime] = "运行时",
        [DoctorLabel.Executable] = "可执行文件",
        [DoctorLabel.CurrentDesktop] = "桌面",
        [DoctorLabel.SessionType] = "会话类型",
        [DoctorLabel.WaylandDisplay] = "Wayland 显示",
        [DoctorLabel.Compositor] = "合成器",
        [DoctorLabel.Registry] = "全局对象列表",
        [DoctorLabel.PortalService] = "门户服务",
        [DoctorLabel.TrayHost] = "托盘宿主",
        [DoctorLabel.Daemon] = "守护进程",
        [DoctorLabel.ServiceFile] = "用户服务",
        [DoctorLabel.ServiceEnabled] = "服务启用状态",
        [DoctorLabel.ServiceActive] = "服务活动状态",
        [DoctorLabel.DesktopEntry] = "桌面条目",
        [DoctorLabel.InterfaceLanguage] = "界面语言",
        [DoctorLabel.LanguageSetting] = "语言设置",
        [DoctorLabel.LanguageOverride] = "WAYSCRIBER_LANGUAGE",
        [DoctorLabel.ToggleShortcut] = "显示或隐藏叠层快捷键",
        [DoctorLabel.ChineseFont] = "中文字体",
        [DoctorLabel.Hyprland] = "Hyprland",
        [DoctorLabel.TakenKeys] = "叠层快捷键"
    };

    private static readonly Dictionary<DoctorStatus, string> StatusCaptions = new( )
    {
        [DoctorStatus.Ok] = "正常",
        [DoctorStatus.Warning] = "注意",
        [DoctorStatus.Missing] = "缺失",
        [DoctorStatus.Info] = "信息"
    };

    private static readonly Dictionary<DoctorFeature, string> FeatureCaptions = new( )
    {
        [DoctorFeature.Overlay] = "覆盖层",
        [DoctorFeature.OverlayFallback] = "没有 layer-shell 时的窗口回退",
        [DoctorFeature.Buffers] = "绘制画面",
        [DoctorFeature.Monitors] = "显示器",
        [DoctorFeature.MonitorGeometry] = "显示器布局和原生导出尺寸",
        [DoctorFeature.Input] = "指针、键盘和触控",
        [DoctorFeature.Activation] = "从其他应用获得焦点",
        [DoctorFeature.CursorShapes] = "光标形状",
        [DoctorFeature.InputMethods] = "输入文字时的输入法",
        [DoctorFeature.FractionalScaling] = "清晰的分数缩放",
        [DoctorFeature.FrameTiming] = "帧计时",
        [DoctorFeature.ScreenCapture] = "冻结、缩放、取色器和带绘图的截图",
        [DoctorFeature.TouchpadPinch] = "触控板捏合缩放",
        [DoctorFeature.ScrollPassthrough] = "滚动叠层下方的窗口",
        [DoctorFeature.Tablet] = "数位板",
        [DoctorFeature.PortalScreenshots] = "通过门户截图",
        [DoctorFeature.ColorPicker] = "通过门户选取屏幕颜色",
        [DoctorFeature.FileDialogs] = "文件对话框",
        [DoctorFeature.OpenFolders] = "打开文件夹、文件和网页",
        [DoctorFeature.GlobalShortcuts] = "显示、隐藏和穿透的门户快捷键，包括 wayscriber:draw-toggle（轻按切换绘制，按住临时绘制）",
        [DoctorFeature.CopyTextFromScreen] = "复制屏幕文字",
        [DoctorFeature.Clipboard] = "复制和粘贴",
        [DoctorFeature.ReplayExport] = "将回放保存为 MP4 或 GIF",
        [DoctorFeature.PdfImport] = "将 PDF 导入为画板",
        [DoctorFeature.ScreenRecording] = "录制屏幕",
        [DoctorFeature.DesktopNotifications] = "桌面通知"
    };

    private static readonly Dictionary<DoctorPathId, string> PathCaptions = new( )
    {
        [DoctorPathId.Config] = "配置",
        [DoctorPathId.Styles] = "样式库",
        [DoctorPathId.Ui] = "记住的选择",
        [DoctorPathId.Session] = "会话",
        [DoctorPathId.Sessions] = "最近会话",
        [DoctorPathId.SessionsFolder] = "命名会话",
        [DoctorPathId.Onboarding] = "新手引导",
        [DoctorPathId.StateFolder] = "状态和日志文件夹",
        [DoctorPathId.Log] = "日志文件",
        [DoctorPathId.UpdateCheck] = "更新检查记录",
        [DoctorPathId.ServiceUnit] = "用户服务文件",
        [DoctorPathId.DesktopEntry] = "桌面条目文件"
    };

    private static readonly Dictionary<SetupFileState, string> FileCaptions = new( )
    {
        [SetupFileState.UndoPending] = "缺失（等待撤销）",
        [SetupFileState.NotInstalled] = "未安装",
        [SetupFileState.Unmanaged] = "已存在（不由安装程序管理）",
        [SetupFileState.Installed] = "已安装",
        [SetupFileState.Changed] = "已更改（备份已保留）"
    };

    private static readonly Dictionary<DoctorSizeUnit, string> SizeCaptions = new( )
    {
        [DoctorSizeUnit.Bytes] = "{0} B",
        [DoctorSizeUnit.KiB] = "{0} KiB",
        [DoctorSizeUnit.MiB] = "{0} MiB"
    };

    private static readonly Dictionary<DoctorCompositorKind, string> CompositorCaptions = new( )
    {
        [DoctorCompositorKind.Hyprland] = "Hyprland",
        [DoctorCompositorKind.Sway] = "Sway"
    };
}
