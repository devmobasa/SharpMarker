using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed class SimplifiedChineseAboutText : AboutText
{
    public override string Copied => "已复制 ✓";

    public override string CopyVersion => "复制版本";

    public override string CopyCommit => "复制提交";

    public override string Version => "版本";

    public override string Commit => "提交";

    public override string UnavailableCommit => "源代码提交不可用";

    public override string UnavailableCommitHelp => "此构建未记录可识别的源代码提交。";

    public override string CopyDetails => "复制详情";

    public override string CopyDetailsHelp => "复制产品名称、版本和源代码提交";

    public override string Close => "关闭";

    public override string ClipboardUnavailable => "剪贴板不可用。";

    public override string OpenReleasePage => "打开发布页面；不会下载任何内容。";

    public override string Website => "网站";

    public override string Documentation => "文档";

    public override string DocumentationDetail => "安装、配置与疑难解答";

    public override string ReleaseNotes => "发行说明";

    public override string ReleaseNotesDetail => "各版本的变化";

    public override string ReportProblem => "报告问题";

    public override string ReportProblemDetail => "打开 wayscriber.com · 会附带应用信息";

    public override string License => "MIT 许可 · 为 Wayland 打造";

    public override string SourceCommit( string revision ) => $"源代码提交 {revision}";

    public override string CopyFailure( string detail ) => $"无法复制：{detail}";

    public override string UpdateAvailable( string version ) => $"有可用更新：{version}";

    public override string ReleasePageFailure( string detail ) => $"无法打开发布页面：{detail}";

    public override string LinkFailure( string detail ) => $"无法打开页面：{detail}";

    public override string Details( BuildInfo build )
    {
        var revision = build.Revision ?? "不可用";

        return $"{BuildInfo.ProductName}\n版本：{build.Version}\n提交：{revision}";
    }
}
