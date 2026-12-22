using System.Globalization;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.App;

internal sealed class SimplifiedChineseTrayText : TrayText
{
    internal override string TrayShowOverlay => "显示叠层";

    internal override string TrayHideOverlay => "隐藏叠层";

    internal override string TrayAnswerQuestion => "回答屏幕标注请求…";

    internal override string TrayInterfaceLanguage => "界面语言…";

    internal override string TraySettings => "设置…";

    internal override string TrayGoLive => "恢复实时画面";

    internal override string TrayFreeze => "冻结";

    internal override string TrayAbout => "关于 Wayscriber";

    internal override string TrayCheckUpdates => "检查更新";

    internal override string TrayQuitAndSave => "退出（保存并停止）";

    internal override string TrayQuit => "退出";

    internal override string TrayCapture => "截图";

    internal override string TrayCaptureFullScreen => "全屏";

    internal override string TrayCaptureActiveWindow => "当前窗口";

    internal override string TrayCaptureRegion => "区域";

    internal override string TrayHelp => "帮助";

    internal override string TrayCommandPalette => "命令面板…";

    internal override string TraySessionSettings => "会话设置…";

    internal override string TrayOpenConfigFile => "打开配置文件";

    internal override string TrayOpenLogFolder => "打开日志文件夹";

    internal override string TrayCopyDebugInfo => "复制调试信息";

    internal override string UpdateAvailable( string version ) => string.Format( CultureInfo.InvariantCulture, "有可用更新：{0}", version );

    internal override string Missing( string path ) => string.Format( CultureInfo.InvariantCulture, "{0} 不存在", path );

    internal override string ConfigFileNotOpened( string reason ) => string.Format( CultureInfo.InvariantCulture, "无法打开配置文件：{0}", reason );

    internal override string LogFolderNotOpened( string reason ) => string.Format( CultureInfo.InvariantCulture, "无法打开日志文件夹：{0}", reason );

    internal override string ReleasePageNotOpened( string reason ) => string.Format( CultureInfo.InvariantCulture, "无法打开发布页面：{0}", reason );

    internal override string OverlayNotOpened => "无法打开叠层";

    internal override string DesktopSessionEnded => "启动 Wayscriber 的桌面会话已结束。Wayscriber 将保存并停止，请重新启动。";

    internal override string OverlayClosed( OverlayExitReason reason ) => reason switch
    {
        OverlayExitReason.ActivationNotObserved => "合成器未将键盘焦点交给叠层。",
        OverlayExitReason.BuffersUnavailable => "无法分配显示缓冲区。",
        OverlayExitReason.HandlerFailures => "叠层多次出错。",
        _ => "合成器关闭了叠层。"
    };
}
