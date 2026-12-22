using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseAppNoticesText : AppNoticesText
{
    private readonly string _operationBlocked;

    private readonly string _recentSessionMissing;

    private readonly string _sessionConflictCopy;

    private readonly string _sessionDeferredCleanup;

    private readonly string _sessionConflictDeferredCleanup;

    private readonly string _visualOnlyWarning;

    private readonly string _configurationNotApplied;

    private readonly string _configurationNotRead;

    private readonly string _updateDisabled;

    private readonly string _installedRelease;

    private readonly string _styleRestoreFailed;

    private readonly string _styleReloadFailed;

    private readonly string _styleConflictUnreadable;

    private readonly string _settingsSaveFailed;

    private readonly string _sessionSavedAs;

    private readonly string _sessionRenamed;

    private readonly string _sanitizedCopySaved;

    private readonly string _sessionFailed;

    private readonly string _sessionNotOpened;

    private readonly string _noticeAndWarning;

    private readonly string _importImageFailed;

    private readonly string _openSessionFailed;

    private readonly string _annotatedCaptureUnavailable;

    private readonly string _restoredAnnotationsOne;

    private readonly string _restoredAnnotationsMany;

    private readonly string _preferredOutputMissing;

    public SimplifiedChineseAppNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        InitializeDebugInfo( transform );
        _recentSessionMissing = transform( "{0} · 缺失" );
        _sessionConflictCopy = transform( "{0} · 原会话已保留；更改已保存为 {1}" );
        _sessionDeferredCleanup = transform( "{0} · 清理或最近会话列表更新已推迟" );
        _sessionConflictDeferredCleanup = transform( "{0} · 原会话已保留；更改已保存为 {1} · 清理或最近会话列表更新已推迟" );
        _visualOnlyWarning = transform( " · 仅视觉效果：{0}" );
        TrayBusy = transform( "请先结束当前交互，再使用托盘" );
        OperationBusy = transform( "请先完成当前操作" );
        _operationBlocked = transform( "请先完成当前操作：{0}" );
        UpdateSettingsInvalid = transform( "已跳过更新检查：请先修正更新设置" );
        UpdateAlreadyChecking = transform( "已在检查更新" );
        UpdateChecking = transform( "正在检查更新…" );
        UpdateTitle = transform( "Wayscriber 更新" );
        ConfigurationSessionUnreadable = transform( "配置未应用：无法读取会话设置 · 保留原设置" );
        ConfigurationInvalidValues = transform( "配置包含无效值；有效设置已应用。" );
        StyleSaved = transform( "样式库已保存" );
        StyleConflict = transform( "预设已在设置中更改；上次预设更改未保存。" );
        MissingImageObject = transform( "图像对象缺失。请恢复其资源文件，再选择“重试图像”。" );
        MissingPageImage = transform( "页面图像缺失。请恢复其资源文件，再选择“重试页面图像”。" );
        SessionCreated = transform( "会话已创建" );
        SessionOpened = transform( "会话已打开" );
        RecentSessionRemoved = transform( "最近会话记录已移除" );
        _configurationNotApplied = transform( "配置未应用：{0} · 保留原设置" );
        _configurationNotRead = transform( "配置未读取：{0}" );
        _updateDisabled = transform( "本次运行已关闭更新检查（{0}=1）" );
        _installedRelease = transform( "已更新到 {0}" );
        _styleRestoreFailed = transform( "无法恢复样式库：{0}" );
        _styleReloadFailed = transform( "样式库未应用：{0} · 保留当前预设" );
        _styleConflictUnreadable = transform( "预设已在设置中更改；上次预设更改未保存。无法读取文件：{0} · 保留当前预设" );
        _settingsSaveFailed = transform( "无法保存 {0}：{1}" );
        _sessionSavedAs = transform( "会话已另存为 {0}" );
        _sessionRenamed = transform( "会话已重命名为 {0}" );
        _sanitizedCopySaved = transform( "脱敏副本已保存：{0}{1} · 原会话仍含未遮盖的像素" );
        _sessionFailed = transform( "会话操作失败：{0}" );
        _sessionNotOpened = transform( "会话未打开：{0}" );
        _noticeAndWarning = transform( "{0} · {1}" );
        _importImageFailed = transform( "导入图像：{0}" );
        _openSessionFailed = transform( "打开会话：{0}" );
        _annotatedCaptureUnavailable = transform( "无法获取带标注的截图：{0}" );
        _restoredAnnotationsOne = transform( "已从上次会话恢复 {0} 条标注" );
        _restoredAnnotationsMany = transform( "已从上次会话恢复 {0} 条标注" );
        _preferredOutputMissing = transform( "首选显示器 {0} 未连接 · 已在其他显示器上打开" );
    }


    public override string TrayBusy { get; }

    public override string OperationBusy { get; }

    public override string OperationBlocked( string operation ) => string.Format( CultureInfo.InvariantCulture, _operationBlocked, operation );

    public override string UpdateSettingsInvalid { get; }

    public override string UpdateAlreadyChecking { get; }

    public override string UpdateChecking { get; }

    public override string UpdateTitle { get; }

    public override string ConfigurationSessionUnreadable { get; }

    public override string ConfigurationInvalidValues { get; }

    public override string StyleSaved { get; }

    public override string StyleConflict { get; }

    public override string MissingImageObject { get; }

    public override string MissingPageImage { get; }

    public override string SessionCreated { get; }

    public override string SessionOpened { get; }

    public override string RecentSessionRemoved { get; }

    public override string ConfigurationNotApplied( string detail ) =>
        string.Format( CultureInfo.InvariantCulture, _configurationNotApplied, detail );

    public override string ConfigurationNotRead( string detail ) =>
        string.Format( CultureInfo.InvariantCulture, _configurationNotRead, detail );

    public override string UpdateDisabled( string environmentName ) =>
        string.Format( CultureInfo.InvariantCulture, _updateDisabled, environmentName );

    public override string InstalledRelease( string version ) => string.Format( CultureInfo.InvariantCulture, _installedRelease, version );

    public override string StyleRestoreFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _styleRestoreFailed, error );

    public override string StyleReloadFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _styleReloadFailed, error );

    public override string StyleConflictUnreadable( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _styleConflictUnreadable, error );

    public override string SettingsSaveFailed( string name, string error ) =>
        string.Format( CultureInfo.InvariantCulture, _settingsSaveFailed, name, error );

    public override string SessionSavedAs( string? name ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionSavedAs, name );

    public override string SessionRenamed( string? name ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionRenamed, name );

    public override string SanitizedCopySaved( string? file, string? visualWarning ) =>
        string.Format( CultureInfo.InvariantCulture, _sanitizedCopySaved, file, visualWarning );

    public override string SessionFailed( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionFailed, reason );

    public override string SessionNotOpened( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionNotOpened, error );

    public override string NoticeAndWarning( string notice, string warning ) =>
        string.Format( CultureInfo.InvariantCulture, _noticeAndWarning, notice, warning );

    public override string ImportImageFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _importImageFailed, error );

    public override string OpenSessionFailed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _openSessionFailed, error );

    public override string AnnotatedCaptureUnavailable( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, _annotatedCaptureUnavailable, reason );

    public override string RestoredAnnotations( int count ) =>
        string.Format( CultureInfo.InvariantCulture, count == 1 ? _restoredAnnotationsOne : _restoredAnnotationsMany, count );

    public override string PreferredOutputMissing( string name ) => string.Format( CultureInfo.InvariantCulture, _preferredOutputMissing, name );

    public override string RecentSessionMissing( string name ) =>
        string.Format( CultureInfo.InvariantCulture, _recentSessionMissing, name );

    public override string SessionConflictCopy( string notice, string copy ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionConflictCopy, notice, copy );

    public override string SessionDeferredCleanup( string notice ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionDeferredCleanup, notice );

    public override string SessionConflictDeferredCleanup( string notice, string copy ) =>
        string.Format( CultureInfo.InvariantCulture, _sessionConflictDeferredCleanup, notice, copy );

    public override string VisualOnlyWarning( string modes ) =>
        string.Format( CultureInfo.InvariantCulture, _visualOnlyWarning, modes );
}
