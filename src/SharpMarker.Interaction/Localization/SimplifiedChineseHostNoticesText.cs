using System.Collections.Frozen;
using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed class SimplifiedChineseHostNoticesText : HostNoticesText
{
    private readonly string _featureUnavailable;

    private readonly string _fixedSetting;

    private readonly string _updatesUnavailable;

    private readonly string _updateAvailable;

    public SimplifiedChineseHostNoticesText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Features = TextTables.Translate( FeaturesTable, transform );
        _featureUnavailable = transform( "{1} 不支持“{0}”。" );
        _fixedSetting = transform( "{0} 不提供守护进程和穿透标签片。" );
        _updatesUnavailable = transform( "{0} 无法检查更新。请从 {1} 获取新版本。" );
        _updateAvailable = transform( "有可用更新：{0}" );
    }

    public override FrozenDictionary<HostFeature, string> Features { get; }

    public override string FeatureUnavailable( string feature, string app ) => string.Format( CultureInfo.InvariantCulture, _featureUnavailable, feature, app );

    public override string FixedSetting( string app ) => string.Format( CultureInfo.InvariantCulture, _fixedSetting, app );

    public override string UpdatesUnavailable( string app, string page ) => string.Format( CultureInfo.InvariantCulture, _updatesUnavailable, app, page );

    public override string UpdateAvailable( string version ) => string.Format( CultureInfo.InvariantCulture, _updateAvailable, version );

    private static Dictionary<HostFeature, string> FeaturesTable => new( )
    {
        [HostFeature.BackgroundSetup] = "后台模式设置",
        [HostFeature.CopyMarkdown] = "复制为 Markdown",
        [HostFeature.SaveBoardMarkdown] = "将画板保存为 Markdown",
        [HostFeature.PasteAsNotes] = "粘贴为便签",
        [HostFeature.Clipboard] = "剪贴板读写",
        [HostFeature.SessionFiles] = "会话文件读写",
        [HostFeature.OperationCompletion] = "操作完成通知"
    };
}
