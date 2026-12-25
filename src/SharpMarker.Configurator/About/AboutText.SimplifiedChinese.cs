namespace SharpMarker.Configurator;

public sealed partial class AboutText
{
    public static AboutText SimplifiedChinese { get; } = new( )
    {
        Copied = "已复制 ✓",
        CopyVersion = "复制版本",
        CopyCommit = "复制提交",
        Version = "版本",
        Commit = "提交",
        UnavailableCommit = "源代码提交不可用",
        UnavailableCommitHelp = "此构建未记录可识别的源代码提交。",
        CopyDetails = "复制详情",
        CopyDetailsHelp = "复制产品名称、版本和源代码提交",
        Close = "关闭",
        ClipboardUnavailable = "剪贴板不可用。",
        OpenReleasePage = "打开发布页面；不会下载任何内容。",
        Website = "网站",
        Documentation = "文档",
        DocumentationDetail = "安装、配置与疑难解答",
        ReleaseNotes = "发行说明",
        ReleaseNotesDetail = "各版本的变化",
        ReportProblem = "报告问题",
        ReportProblemDetail = "打开 wayscriber.com · 会附带应用信息",
        License = "MIT 许可 · 为 Wayland 打造",
        SourceCommitFormat = "源代码提交 {0}",
        CopyFailureFormat = "无法复制：{0}",
        UpdateAvailableFormat = "有可用更新：{0}",
        ReleasePageFailureFormat = "无法打开发布页面：{0}",
        LinkFailureFormat = "无法打开页面：{0}",
        DetailsFormat = "{0}\n版本：{1}\n提交：{2}",
        MissingCommit = "不可用"
    };
}
