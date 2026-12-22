using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseTourText : TourText
{
    private readonly string _plain;

    private readonly string _red;

    private readonly string _size;

    private readonly string _both;

    private readonly string _draw;

    private readonly string _drawAndClear;

    private readonly string _hideWithKey;

    private readonly string _hide;

    private readonly string _position;

    private readonly string _tip;

    private readonly string _continueHint;

    private readonly string _paletteTip;

    public SimplifiedChineseTourText( Func<string, string>? transform = null ) : base( transform, TitleCaptions, GoalCaptions, BodyCaptions, DiscoveryCaptions )
    {
        transform ??= static value => value;
        _plain = transform( "在工具栏或菜单中选择两者。" );
        _red = transform( "在工具栏或菜单中选择两者，或按 {0} 选红色。" );
        _size = transform( "在工具栏或菜单中选择两者，按 {0} 或 {1} 调整大小。" );
        _both = transform( "在工具栏或菜单中选择两者，或按 {0} 选红色，按 {1} 或 {2} 调整大小。" );
        _draw = transform( "在示例白板上标出错误，然后撤销标记。" );
        _drawAndClear = transform( "在示例白板上标出错误，然后撤销标记。{0} 清空全部绘图，撤销可恢复。" );
        _hideWithKey = transform( "按 Escape 隐藏叠层。按 {0} 再次打开并查看快捷键。" );
        _hide = transform( "按 Escape 隐藏叠层。要再次打开，请从应用启动器或托盘图标启动 Wayscriber。" );
        _position = transform( "导览 · {0}/{1}" );
        _tip = transform( "提示：{0} 执行 {1}" );
        _paletteTip = transform( "提示：按 {0} 并输入 {1}" );
        TouchTapUndo = transform( "双指轻点可撤销。" );
        Completed = transform( "导览完成 · 可从命令面板重播导览" );
        Skipped = transform( "已跳过导览 · 可从命令面板重播导览" );
        Finish = transform( "完成" );
        Next = transform( "下一步" );
        Back = transform( "返回" );
        ReadyTitle = transform( "Wayscriber 已就绪" );
        ReadyBody = transform( "打开命令面板，查找更多工具。" );
        ReadyAtLogin = transform( "登录时，Wayscriber 会在后台启动。打开命令面板，查找更多工具。" );
        ShowHideOverlay = transform( "显示或隐藏叠层" );
        Unbound = transform( "无快捷键" );
        TryAgain = transform( "再试一次" );
        SetupPosition = transform( "首次运行" );
        PermissionTitle = transform( "屏幕录制 · 0/1 项" );
        PermissionBody = transform( "Wayscriber 为截图和绘图工具读取屏幕，并在这台 Mac 上处理图像。" );
        PermissionAllow = transform( "允许…" );
        ImportTitle = transform( "从 Wayscriber 0.9 导入" );
        ImportCopied = transform( "已复制导入说明。" );
        ImportCopyCommand = transform( "复制命令" );
        ImportCopyPrompt = transform( "复制请求" );
        ImportSkip = transform( "跳过导入" );
        _importPreview = transform( "预览发现 {0} 项设置和 {1} 个绘图。保留源文件。请手动设置自定义白板和旧工具栏布局。" );
        _importPrompt = transform( "请运行 {1} 预览 Wayscriber 0.9 导入，显示报告并等我确认后再运行 {0}。" );
        _integrationProgress = transform( "桌面集成 · 已完成 {0}/{1} 项" );
        PracticeBoard = transform( "示例白板" );
        PracticeSample = transform( "示例：4 + 3 = 8" );
        _continueHint = transform( "{0} · 空格" );
        Skip = transform( "跳过导览" );
        GotIt = transform( "知道了" );
        BackgroundStep = new( IntegrationProgress( 0 ), [], true );
        BackgroundBody = transform( "设置服务、桌面入口和快捷键。按 Y 立即安装服务和桌面入口。" );
        IntegrationSetup = transform( "设置…" );
        BackgroundLater = transform( "可稍后在设置 › 后台中设置后台模式。" );
        BackgroundDaemonDisabled = transform( "守护进程模式已禁用。请先在设置 › 守护进程中启用。" );
        _backgroundSucceeded = transform( "已启用后台模式，将于下次登录运行。服务文件：{0}" );
        _backgroundFailed = transform( "无法启用后台模式：{0}" );
    }

    public override string TouchTapUndo { get; }

    public override string Completed { get; }

    public override string Skipped { get; }

    public override string Finish { get; }

    public override string Next { get; }

    public override string Back { get; }

    public override string ReadyTitle { get; }

    public override string ReadyBody { get; }

    public override string ReadyAtLogin { get; }

    public override string ShowHideOverlay { get; }

    public override string Unbound { get; }

    public override string TryAgain { get; }

    public override string SetupPosition { get; }

    public override string PermissionTitle { get; }

    public override string PermissionBody { get; }

    public override string PermissionAllow { get; }

    public override string ImportTitle { get; }

    public override string ImportCopied { get; }

    public override string ImportCopyCommand { get; }

    public override string ImportCopyPrompt { get; }

    public override string ImportSkip { get; }

    private readonly string _importPreview;

    private readonly string _importPrompt;

    public override string ImportPreview( int settings, int drawings ) => string.Format( CultureInfo.InvariantCulture, _importPreview, settings, drawings );

    public override string ImportPrompt( string command, string dryRun ) =>
        string.Format( CultureInfo.InvariantCulture, _importPrompt, command, dryRun );

    private readonly string _integrationProgress;

    public override string IntegrationProgress( int done ) => string.Format( CultureInfo.InvariantCulture, _integrationProgress, done, IntegrationPartCount );

    public override string PracticeBoard { get; }

    public override string PracticeSample { get; }

    public override string ContinueHint( string action ) => string.Format( CultureInfo.InvariantCulture, _continueHint, action );

    public override string Skip { get; }

    public override string GotIt { get; }

    public override string ColorAndSizeBody( string? red, string? larger, string? smaller )
    {
        if ( larger is not null && smaller is not null )
        {
            return SizeBody( red, larger, smaller );
        }

        return red is null ? _plain : string.Format( CultureInfo.InvariantCulture, _red, red );
    }

    public override string DrawBody( string? clear ) =>
        clear is null ? _draw : string.Format( CultureInfo.InvariantCulture, _drawAndClear, clear );

    public override string HideBody( string? showHide ) =>
        showHide is null ? _hide : string.Format( CultureInfo.InvariantCulture, _hideWithKey, showHide );

    private string SizeBody( string? red, string larger, string smaller )
    {
        if ( red is null )
        {
            return string.Format( CultureInfo.InvariantCulture, _size, larger, smaller );
        }

        return string.Format( CultureInfo.InvariantCulture, _both, red, larger, smaller );
    }

    public override string Position( int position, int count ) => string.Format( CultureInfo.InvariantCulture, _position, position, count );

    public override string Tip( string key, string command ) => string.Format( CultureInfo.InvariantCulture, _tip, key, command );

    public override string PaletteTip( string key, string command ) => string.Format( CultureInfo.InvariantCulture, _paletteTip, key, command );
}
