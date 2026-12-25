namespace SharpMarker.Configurator;

public sealed partial class SettingsSearchText
{
    public static SettingsSearchText SimplifiedChinese { get; } = new( )
    {
        Title = "搜索结果",
        Hint = "检查拼写，或尝试使用更少、更短的词。",
        Unbound = "未绑定",
        TemplateCaption = "画板模板",
        AllResults = "全部结果",
        Scopes = "按分区筛选结果",
        BackToResults = "返回搜索结果",
        BackHelp = "返回搜索结果（Alt+Left）。按 Alt+Right 再次打开该结果。",
        EmptyFormat = "没有与“{0}”匹配的设置。",
        OneResultOneSectionFormat = "在 {1} 个分区中找到 {0} 项结果",
        OneResultManySectionsFormat = "在 {1} 个分区中找到 {0} 项结果",
        ManyResultsOneSectionFormat = "在 {1} 个分区中找到 {0} 项结果",
        ManyResultsManySectionsFormat = "在 {1} 个分区中找到 {0} 项结果",
        GroupTitleFormat = "{0} · {1}",
        ResultNameFormat = "{0}，{1}",
        ChordSeparator = "、",
        TemplateDescriptionFormat = "画板模板 · {0}",
        CommandDescriptionFormat = "{0} · {1}",
        ChangedCommandDescriptionFormat = "{0} · {1} · 默认 {2}",
        OneScopeNameFormat = "{0}，{1} 项结果",
        ManyScopeNameFormat = "{0}，{1} 项结果",
        OneScopeSummaryFormat = "{0} · {1} 项结果",
        ManyScopeSummaryFormat = "{0} · {1} 项结果"
    };
}
