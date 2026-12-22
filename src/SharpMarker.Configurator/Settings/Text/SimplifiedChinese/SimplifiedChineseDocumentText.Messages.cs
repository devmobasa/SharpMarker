namespace SharpMarker.Configurator;

public sealed partial class SimplifiedChineseDocumentText : DocumentText
{
    public override string ConfigUnsupportedRead( string file ) => $"无法读取 {file} · 请使用兼容的应用版本";

    public override string ConfigUnsupportedWrite( string file ) => $"无法替换采用较新架构的 {file}；请使用兼容的应用版本";

    public override string ConfigReadFailed( string file ) => $"无法读取 {file} · 保存前请明确选择替换";

    public override string ConfigWriteBlocked( string file ) => $"无法覆盖保存 {file} · 请选择替换损坏的文件";

    public override string StylesReadFailed( string error ) => $"无法读取样式库：{error} · 保存前请明确选择替换";

    public override string StylesWriteBlocked( string error ) => $"无法覆盖保存无法读取的样式库：{error} · 请选择替换损坏的文件";

    public override string SaveFailed( string error ) => $"保存失败：{error} · 编辑已保留";

    public override string LoadedIssues( string issues ) => $"加载时发现问题 · {issues}";

    public override string Issue( string key, string error ) => $"{key}：{error}";

    public override string SlotCount( int count ) => FormattableString.Invariant( $"样式库需要 {count} 个预设槽位。" );

    public override string UnusedValues( int count ) => FormattableString.Invariant( $"有 {count} 个值无法使用。保存时会重置。" );

    public override string UnusedEntries( int count, string file ) =>
        FormattableString.Invariant( $"有 {count} 个条目无法使用。在您更正或移除之前，它们会原样保留在 {file} 中。" );

    public override string Entry( string list, int number ) => FormattableString.Invariant( $"{list} · 第 {number} 项" );

    public override string RepeatedEntry => "另一个条目使用了相同的 ID";
}
