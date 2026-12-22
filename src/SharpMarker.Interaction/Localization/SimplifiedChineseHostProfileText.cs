using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseHostProfileText : HostProfileText
{
    private readonly string _notLoaded;

    private readonly string _notReloaded;

    private readonly string _notSaved;

    private readonly string _tourStaysOff;

    private readonly string _fileKept;

    private readonly string _fileNotSaved;

    private readonly string _stylesNotSaved;

    private readonly string _originalKept;

    private readonly string _defaultsWithCopy;

    private readonly string _defaultsUntilFixed;

    private readonly string _unreadable;

    public SimplifiedChineseHostProfileText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Settings = TextTables.Translate( SettingsTable, transform );
        _notLoaded = transform( "无法加载设置。{0}" );
        _notReloaded = transform( "无法重新加载设置。{0}" );
        _notSaved = transform( "无法保存{0}。{1}" );
        _tourStaysOff = transform( "无法使用 {0}，文件保持不变；导览不会启动（{1}）。" );
        ReloadedMeanwhile = transform( "重新加载期间设置已更改；请在重新加载后重试。" );
        _fileKept = transform( "{0} 保持不变；请修复或删除该文件后再保存。" );
        _fileNotSaved = transform( "无法保存 {0}：{1}。" );
        _stylesNotSaved = transform( "无法保存样式库：{0}" );
        _originalKept = transform( "无法使用 {0}，已保留其原始内容（{1}）。" );
        _defaultsWithCopy = transform( "无法使用 {0}，因此采用默认值；副本已保留为 {1}（{2}）。" );
        _defaultsUntilFixed = transform( "无法使用 {0}，文件保持不变；修复之前采用默认值（{1}）。" );
        _unreadable = transform( "无法完整读取 Windows 配置文件夹（{0}）。" );
        Busy = transform( "某个 Windows 设置文件正在更改或被其他进程占用。" );
    }

    public override FrozenDictionary<HostSetting, string> Settings { get; }

    public override string NotLoaded( string reason ) => string.Format( CultureInfo.InvariantCulture, _notLoaded, reason );

    public override string NotReloaded( string reason ) => string.Format( CultureInfo.InvariantCulture, _notReloaded, reason );

    public override string NotSaved( string setting, string reason ) => string.Format( CultureInfo.InvariantCulture, _notSaved, setting, reason );

    public override string TourStaysOff( string file, string problem ) => string.Format( CultureInfo.InvariantCulture, _tourStaysOff, file, problem );

    public override string ReloadedMeanwhile { get; }

    public override string FileKept( string file ) => string.Format( CultureInfo.InvariantCulture, _fileKept, file );

    public override string FileNotSaved( string file, string problem ) => string.Format( CultureInfo.InvariantCulture, _fileNotSaved, file, problem );

    public override string StylesNotSaved( string problem ) => string.Format( CultureInfo.InvariantCulture, _stylesNotSaved, problem );

    public override string OriginalKept( string file, string problem ) => string.Format( CultureInfo.InvariantCulture, _originalKept, file, problem );

    public override string DefaultsWithCopy( string file, string copy, string problem ) =>
        string.Format( CultureInfo.InvariantCulture, _defaultsWithCopy, file, copy, problem );

    public override string DefaultsUntilFixed( string file, string problem ) =>
        string.Format( CultureInfo.InvariantCulture, _defaultsUntilFixed, file, problem );

    public override string Unreadable( string problem ) => string.Format( CultureInfo.InvariantCulture, _unreadable, problem );

    public override string Busy { get; }

    private static Dictionary<HostSetting, string> SettingsTable => new( )
    {
        [HostSetting.Toolbar] = "工具栏",
        [HostSetting.Overlay] = "叠层选项",
        [HostSetting.PaletteRecents] = "命令面板的最近记录",
        [HostSetting.Configuration] = "设置",
        [HostSetting.Styles] = "样式",
        [HostSetting.TourProgress] = "导览进度",
        [HostSetting.ReleaseNotice] = "更新内容",
        [HostSetting.RecoveryNotice] = "恢复副本提示的状态"
    };
}
