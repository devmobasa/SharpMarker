using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed class SimplifiedChineseRenderProfilesText : RenderProfilesText
{
    public override string Edit => "编辑";

    public override string BuiltIn => "内置颜色配置始终可用。创建副本后即可编辑副本。";

    public override string Duplicate => "创建副本";

    public override string Undo => "撤销";

    public override string DeleteQuestion => "删除此颜色配置？";

    public override string ResetOverrides => "重置覆盖";

    public override string Modified => "已修改";

    public override string CopyName( string name ) => $"{name} 副本";

    public override string AddProfile => "添加颜色配置";

    public override string Name => "名称";

    public override string Id => "标识符";

    public override string AddMapping => "添加映射";

    public override string RemoveProfile => "移除颜色配置";

    public override string FromRgb => "源 RGB";

    public override string ToRgb => "目标 RGB";

    public override string RemoveMapping => "移除映射";

    public override IReadOnlyDictionary<string, string> BuiltIns { get; } = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [RenderProfileNames.Normal] = "常规",
        [RenderProfileNames.Print] = "打印",
        [RenderProfileNames.HighContrast] = "高对比度"
    }.ToFrozenDictionary( StringComparer.Ordinal );

    public override IReadOnlyDictionary<RenderProfileExport, string> ExportChoices { get; } = new Dictionary<RenderProfileExport, string>
    {
        [RenderProfileExport.Off] = "关",
        [RenderProfileExport.Active] = "当前",
        [RenderProfileExport.Profile] = "颜色配置"
    }.ToFrozenDictionary( );

    public override IReadOnlyDictionary<RenderProfileProblem, string> Problems { get; } = new Dictionary<RenderProfileProblem, string>
    {
        [RenderProfileProblem.InvalidId] = "选择非空标识，且不能为 normal、print 或 high-contrast",
        [RenderProfileProblem.InvalidMapping] = "映射需要精确的 RGB 颜色，如 #FF0000",
        [RenderProfileProblem.DuplicateId] = "另一个颜色配置使用了此标识"
    }.ToFrozenDictionary( );
}
