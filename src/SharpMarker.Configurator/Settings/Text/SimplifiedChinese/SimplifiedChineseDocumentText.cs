using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseDocumentText : DocumentText
{
    public SimplifiedChineseDocumentText( ConfigurationNoticesText notices )
    {
        ArgumentNullException.ThrowIfNull( notices );

        Notices = notices;
    }

    public override string Loading => "正在加载";

    public override string Loaded => "已加载";

    public override string Unsaved => "未保存的编辑";

    public override string Saved => "已保存";

    public override string SavedSnapshot => "快照已保存 · 仍有更新的编辑";

    public override string ReloadBlocked => "重新加载前请保存或放弃编辑";

    public override string ReloadSuperseded => "重新加载未改动更新的编辑";

    public override string ConfigLoadRequired => "保存前请加载配置";

    public override string StylesLoadRequired => "保存前请加载样式库";

    public override string StylesUnsupportedRead => "无法读取样式库 · 请使用兼容的应用版本";

    public override string StylesUnsupportedWrite => "无法替换采用较新架构的样式库；请使用兼容的应用版本";

    public override string UnsupportedLibrary => "不支持的样式库或样式库为空。";

    public override string InvalidPreset => "无效的样式预设。";

    public override string InvalidPalette => "无效的调色板。";

    public override string InvalidSlot => "无效的预设槽位。";

    public override string InvalidPolygonDefaults => "无效的多边形默认值。（参数“Polygon”）";

    public override string InvalidToolSnapshot => "无效的工具快照。";

    public override ConfigurationNoticesText Notices { get; }

    public override string IssueList( IEnumerable<string> issues ) => string.Join( "；", issues );
}
