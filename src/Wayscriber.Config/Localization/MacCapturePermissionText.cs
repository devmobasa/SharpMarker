namespace Wayscriber.Config;

/// <summary>Screen Recording copy shared by the Mac window and the app bundle.</summary>
public abstract class MacCapturePermissionText(
    string title, string purpose, string enable, string allow, string granted, string openManually, string openFailed, string waiting,
    string relaunch, string openSettings, string retry )
{
    public string Title { get; } = title;

    public string Purpose { get; } = purpose;

    public string Enable { get; } = enable;

    public string Allow { get; } = allow;

    public string Granted { get; } = granted;

    public string OpenManually { get; } = openManually;

    public string OpenFailed { get; } = openFailed;

    public string Waiting { get; } = waiting;

    public string Relaunch { get; } = relaunch;

    public string OpenSettings { get; } = openSettings;

    public string Retry { get; } = retry;

    public static MacCapturePermissionText For( string language ) =>
        language == UiLanguageNames.SimplifiedChinese ? SimplifiedChineseMacCapturePermissionText.Instance : EnglishMacCapturePermissionText.Instance;
}

file sealed class EnglishMacCapturePermissionText( ) : MacCapturePermissionText(
        "Screen Recording",
        "Wayscriber reads your screen for screenshots, recording and drawing tools and processes the pixels on this Mac.",
        "Turn on Wayscriber in Screen Recording settings. If it is already on, remove it with the “-” button and add it again.",
        "Allow…",
        "Screen Recording access is ready. You can retry capture.",
        "Open Privacy & Security in System Settings, choose Screen Recording and enable Wayscriber. If prompted, quit and reopen the app. Retry capture.",
        "System Settings could not open. Open it manually.",
        "Waiting for Screen Recording access · 0 of 1 granted",
        "Relaunch Wayscriber",
        "Open Screen Recording settings…",
        "Retry capture" )
{
    internal static readonly MacCapturePermissionText Instance = new EnglishMacCapturePermissionText( );
}

file sealed class SimplifiedChineseMacCapturePermissionText( ) : MacCapturePermissionText(
        "屏幕录制",
        "Wayscriber 为截图、录制和绘图工具读取屏幕，并在这台 Mac 上处理像素。",
        "请在屏幕录制设置中启用 Wayscriber。如果开关已经打开，请点击“-”按钮将其移除，然后重新添加。",
        "允许…",
        "屏幕录制权限已就绪。可以重试截图。",
        "在系统设置中打开隐私与安全性，选择屏幕录制并启用 Wayscriber。按提示退出并重新打开应用，然后重试截图。",
        "无法打开系统设置，请手动打开。",
        "等待屏幕录制权限 · 已授予 0/1 项",
        "重新打开 Wayscriber",
        "打开屏幕录制设置…",
        "重试截图" )
{
    internal static readonly MacCapturePermissionText Instance = new SimplifiedChineseMacCapturePermissionText( );
}
