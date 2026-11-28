using SharpMarker.Config;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Replay;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseChromeMenuText : ChromeMenuText
{
    public override string Zoom => "缩放标签片";

    public override string Toolbar => "工具栏";

    public override string Badge => "画板标记";

    public override string OnlyZoomed => "仅缩放时显示";

    public override string HideZoom => "隐藏缩放标签片";

    public override string Timer => "演示计时器";

    public override string TimerStart => "开始";

    public override string TimerPause => "暂停";

    public override string TimerReset => "重置";

    public override string TimerCustom => "设置时间…";

    public override string TimerPrompt => "分钟数，1 到 600。按 Enter 设置计时器，按 Escape 取消。";

    public override string HideTimer => "隐藏演示计时器";

    public override string TimerSettings => "演示计时器设置…";

    public override string RestoreTimer => "计时器已隐藏，仍在运行。在命令面板运行显示演示计时器可再次显示。";

    public override string TimerMinutes( int minutes ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0} 分", minutes );

    public override string RecordingWarning => "屏幕上的所有内容都会被录制。请在隐私内容出现前将其遮盖。";

    public override string RecordingStart => "开始";

    public override string RecordingCancel => "取消";

    public override string RecordingChip( TimeSpan elapsed ) => "● " + RecordingClock( elapsed );

    public override string ReplayRangeTitle => "回放范围";

    public override string ReplayFormatTitle => "保存为";

    public override string ReplayScopeTitle => "回放内容";

    public override string ReplaySpeedTitle => "回放速度";

    public override string ReplayMoreTitle => "回放选项";

    public override string ReplayKeysTitle => "回放按键";

    public override IReadOnlyList<(string Action, string Keys)> ReplayKeys { get; } =
    [
        ("播放或暂停", ReplayKeyNames.PlayOrPause),
        ("后退或前进一步", ReplayKeyNames.Step),
        ("转到范围的起点或终点", ReplayKeyNames.RangeEnds),
        ("在此设置范围起点", ReplayKeyNames.SetStart),
        ("在此设置范围终点", ReplayKeyNames.SetEnd),
        ("剪掉一段", ReplayKeyNames.Cut),
        ("保存该范围", ReplayKeyNames.Save),
        ("保存并复制文件", ReplayKeyNames.Copy),
        ("显示这些按键", ReplayKeyNames.Keys),
        ("关闭", ReplayKeyNames.Close)
    ];

    public override string ReplayPacingTitle => "节奏";

    public override string ReplayHoldFirstTitle => "第一帧停留";

    public override string ReplayHoldLastTitle => "最后一帧停留";

    public override string ReplaySizeTitle => "视频大小";

    public override string ReplayLivePageTitle => "实时页面背景";

    public override string ReplayTransitionTitle => "页面之间";

    public override string ReplayCut => "从此处剪切";

    public override string ReplayCutEnd => "剪切到此处";

    public override string ReplayCutRestore => "恢复";

    public override string ReplayTransitionName( ReplayPageTransition transition ) => transition switch
    {
        ReplayPageTransition.FadeBlack => "淡出到黑色",
        ReplayPageTransition.FadeWhite => "淡出到白色",
        _ => "硬切"
    };

    public override string ReplayAnimateStrokes => "笔画动画";

    public override string ReplaySettingsLink => "回放设置…";

    public override string ReplayOption( string title, string value ) => title + "：" + value;

    public override string ReplaySeconds( int seconds ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, "{0} 秒", seconds );

    public override string ReplayPacingName( ReplayPacing pacing ) => pacing == ReplayPacing.RealTiming ? "真实时间" : "均匀步调";

    public override string ReplaySizeName( ReplaySize size ) => size switch
    {
        ReplaySize.Screen => "屏幕",
        ReplaySize.P1080 => "1080p",
        ReplaySize.P720 => "720p",
        ReplaySize.P540 => "540p",
        _ => "自动"
    };

    public override string ReplayLivePageName( ReplayLivePage page ) => page switch
    {
        ReplayLivePage.Black => "黑色",
        ReplayLivePage.Transparent => "透明（仅 GIF）",
        _ => "白色"
    };

    public override string ReplayScopeName( ReplayScope scope ) => scope == ReplayScope.Board ? "当前画板" : "当前页";

    public override string ReplaySave => "保存";


    public override string ReplayMoreOptions => "更多选项";

    public override string ReplayRangeName( ReplayRange range, int steps, int minutes ) => range switch
    {
        ReplayRange.LastSteps => string.Format( System.Globalization.CultureInfo.InvariantCulture, "最后 {0} 步", steps ),
        ReplayRange.LastMinutes => string.Format( System.Globalization.CultureInfo.InvariantCulture, "最后 {0} 分钟", minutes ),
        ReplayRange.SincePause => "自上次暂停以来",
        ReplayRange.SinceClear => "自上次清除以来",
        ReplayRange.BetweenMarks => "标记之间",
        ReplayRange.Custom => "自定义",
        _ => "全部"
    };

    public override string ReplaySpeedName( ReplaySpeed speed ) => speed switch
    {
        ReplaySpeed.Half => "0.5×",
        ReplaySpeed.Double => "2×",
        ReplaySpeed.Quadruple => "4×",
        ReplaySpeed.Normal => "1×",
        _ => string.Format( System.Globalization.CultureInfo.InvariantCulture, "适应 {0} 秒", ReplaySpeeds.FitSeconds( speed ) )
    };

    public override string ReplayReadout( int steps, int total, int seconds ) =>
        string.Format( System.Globalization.CultureInfo.InvariantCulture, "{1} 步中的 {0} 步 · {2} 秒", steps, total, seconds );

    public override string HideStatus => "隐藏状态栏";

    public override string HideBadge => "隐藏画板标记";

    public override string HideHud => "隐藏输入提示";

    public override string HideItem => "从此布局隐藏";

    public override string Shortcut => "更改快捷键…";

    public override string Options => "工具选项…";

    public override string ZoomSettings => "缩放标签片设置…";

    public override string StatusSettings => "状态栏设置…";

    public override string ToolbarSettings => "工具栏设置…";

    public override string BadgeSettings => "画板标记设置…";

    public override string Full => "完整";

    public override string Micro => "紧凑";

    public override string Hidden => "隐藏";

    public override string ShortcutHints => "快捷键提示";

    public override string Size => "大小";

    public override string ResetSize => "恢复默认大小";

    public override string RestoreZoom => "已隐藏缩放标签片。在命令面板运行显示缩放标签片可再次显示。";

    public override string RestoreStatus => "已隐藏状态栏。在命令面板运行显示状态栏可再次显示。";

    public override string RestoreBadge => "已隐藏画板标记。在命令面板运行显示浮动画板/页面标记可再次显示。";

    public override string RestoreHud => "已隐藏输入提示。在命令面板运行显示输入提示可再次显示。";
}
