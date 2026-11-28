using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Services.Tray;

namespace SharpMarker.App;

internal sealed class SimplifiedChineseTrayText : TrayText
{
    internal override string LiveState( bool shown, string board, int page, int count ) =>
        string.Format( CultureInfo.InvariantCulture, "{0} · {1} · 第 {2} 页，共 {3} 页", States[shown ? TrayIconState.Shown : TrayIconState.Hidden],
            board, page, count );

    internal override string TrayShowOverlay => "显示叠层";

    internal override string TrayHideOverlay => "隐藏叠层";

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

    internal override IReadOnlyDictionary<TrayIconState, string> States { get; } = new Dictionary<TrayIconState, string>
    {
        [TrayIconState.Hidden] = "隐藏",
        [TrayIconState.Shown] = "已显示",
        [TrayIconState.Passthrough] = "穿透",
        [TrayIconState.Frozen] = "已冻结",
        [TrayIconState.Drawing] = "绘图"
    }.ToFrozenDictionary( );

    internal override string Description( TrayIconState state, string board, int number, int count, string page ) =>
        string.Format( CultureInfo.InvariantCulture, "{0} · {1} · 页面 {2}/{3} · {4}", States[state], board, number, count, page );

    internal override string UpdateAvailable( string version ) => string.Format( CultureInfo.InvariantCulture, "有可用更新：{0}", version );

    internal override string Missing( string path ) => string.Format( CultureInfo.InvariantCulture, "{0} 不存在", path );

    internal override string ConfigFileNotOpened( string reason ) => string.Format( CultureInfo.InvariantCulture, "无法打开配置文件：{0}", reason );

    internal override string LogFolderNotOpened( string reason ) => string.Format( CultureInfo.InvariantCulture, "无法打开日志文件夹：{0}", reason );

    internal override string ReleasePageNotOpened( string reason ) => string.Format( CultureInfo.InvariantCulture, "无法打开发布页面：{0}", reason );
}
