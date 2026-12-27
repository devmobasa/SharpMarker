using Wayscriber.Config;
using LocalNames = Wayscriber.Configurator.SettingsCatalogNames;

namespace Wayscriber.Configurator;

/// <summary>The Simplified Chinese words people search for that a setting does not use itself, keyed by configuration path.</summary>
public sealed partial class SimplifiedChineseSettingsText : SettingsText
{
    private static readonly Dictionary<string, string> Keywords = new( StringComparer.Ordinal )
    {
        [LocalNames.UiTheme] = "深色 浅色 暗色 外观",
        [LocalNames.UiReducedMotion] = "动效 特效 无障碍",
        [LocalNames.OverlayPreferredOutput] = "主屏 主显示器 屏幕",
        [LocalNames.OverlayOnboardingHints] = "教程 新手 引导",
        [LocalNames.OverlayControlsDodge] = "遮挡 避让 让开",
        [ToolbarNames.ScaleSetting] = "放大 缩小 变大",
        [LocalNames.ToolbarIdleFade] = "闲置 不透明度",
        [LocalNames.InputHudEnabled] = "击键 键盘 按键显示",
        [LocalNames.ClickHighlightEnabled] = "点击效果 光标 鼠标",
        [LocalNames.PassthroughScrollPassthrough] = "鼠标 滚轮 触摸板 滚动 穿透",
        [LocalNames.DrawingDefaultColor] = "笔色 上色 涂色",
        [LocalNames.DrawingDefaultThickness] = "粗细 笔刷 线宽",
        [LocalNames.DrawingSmoothingPasses] = "防抖 手抖 稳定",
        [LocalNames.CaptureScreenshotDirectory] = "存放 路径 位置 目录",
        [LocalNames.CaptureFormat] = "图片类型 jpeg jpg png",
        [LocalNames.CaptureShowRegionLoupe] = "放大镜",
        [LocalNames.SessionRestoreOnStart] = "接着画 上次 继续",
        [LocalNames.SessionCompress] = "磁盘 空间 zip",
        [LocalNames.DaemonEnabled] = "自启 启动 服务",
        [LocalNames.DaemonTray] = "通知区域 状态图标",
        [Wayscriber.Config.ToggleShortcut.Path] = "热键 全局",
        [LocalNames.DaemonUpdateCheck] = "升级 新版",
        [LocalNames.PerformanceUseFrameCallbacks] = "垂直同步 帧率",
        [LocalNames.PerformanceEnableAntialiasing] = "锯齿",
        [LocalNames.LoggingMinimumLevel] = "调试 详细"
    };
}
