using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Config;

public sealed class SimplifiedChineseConfigurationNoticesText : ConfigurationNoticesText
{
    private readonly string _fontCatalogueUnavailable;

    private readonly string _sharedStateDirectory;

    private readonly string _fileIssue;

    private readonly string _symbolicLink;

    public SimplifiedChineseConfigurationNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        _sharedStateDirectory = transform( "状态文件夹解析为共享目录；其权限未更改：{0}" );
        _fileIssue = transform( "{0}：{1}" );
        _symbolicLink = transform( "{0} 是符号链接，Wayscriber 不会跟随符号链接" );
        _fontCatalogueUnavailable = transform( "字体目录不可用；使用通用回退字体。{0}" );
        NoInstalledFonts = transform( "未找到已安装的字体；使用通用回退字体。" );
        Errors = new Dictionary<SettingsError, string>
        {
            [SettingsError.NotFound] = transform( "未找到" ),
            [SettingsError.InvalidJson] = transform( "JSON 无效" ),
            [SettingsError.UnsupportedSchema] = transform( "不支持的架构版本" ),
            [SettingsError.InvalidValue] = transform( "无效值" ),
            [SettingsError.UnknownKey] = transform( "未知配置键" ),
            [SettingsError.KeyAlias] = transform( "配置键别名" ),
            [SettingsError.DuplicateKey] = transform( "重复的配置键" ),
            [SettingsError.Conflict] = transform( "冲突" ),
            [SettingsError.Locked] = transform( "已锁定" ),
            [SettingsError.Io] = transform( "读写错误" ),
            [SettingsError.TooLarge] = transform( "大小超限" ),
            [SettingsError.UnknownFont] = transform( "未知字体" ),
            [SettingsError.FontCatalogUnavailable] = transform( "字体目录不可用" ),
            [SettingsError.SymbolicLink] = transform( "文件是符号链接，Wayscriber 不会跟随符号链接" )
        }.ToFrozenDictionary( );
    }

    public override string NoInstalledFonts { get; }

    public override string FontCatalogueUnavailable( string reason ) =>
        string.Format( CultureInfo.InvariantCulture, _fontCatalogueUnavailable, reason );

    public override IReadOnlyDictionary<SettingsError, string> Errors { get; }

    public override string SharedStateDirectory( string path ) => string.Format( CultureInfo.InvariantCulture, _sharedStateDirectory, path );

    public override string SymbolicLink( string file ) => string.Format( CultureInfo.InvariantCulture, _symbolicLink, file );

    protected override string FileIssue( string file, string error ) => string.Format( CultureInfo.InvariantCulture, _fileIssue, file, error );
}
