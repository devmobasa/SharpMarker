namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCommandPanelText
{
    private static readonly IReadOnlyDictionary<MarkdownTextKey, string> MarkdownCaptions = new Dictionary<MarkdownTextKey, string>
    {
        [MarkdownTextKey.Empty] = "没有可复制的文本",
        [MarkdownTextKey.CopiedOne] = "已将 {0} 个文本项复制为 Markdown",
        [MarkdownTextKey.CopiedMany] = "已将 {0} 个文本项复制为 Markdown",
        [MarkdownTextKey.Help] = "复制所选文本；未选择对象时复制整个页面。便签和通过箭头连接的编号标记转换为列表"
    };

    private static readonly IReadOnlyDictionary<MarkdownExportTextKey, string> MarkdownExportCaptions = new Dictionary<MarkdownExportTextKey, string>
    {
        [MarkdownExportTextKey.PageLabel] = "第 {0} 页",
        [MarkdownExportTextKey.Saved] = "已将画板保存为 Markdown：{0}",
        [MarkdownExportTextKey.Failed] = "无法将画板保存为 Markdown：{0}",
        [MarkdownExportTextKey.DurabilityUnconfirmed] = "Markdown 文件夹已保存，但无法确认已持久写入：{0}",
        [MarkdownExportTextKey.Disabled] = "配置中已禁用 Markdown 导出。",
        [MarkdownExportTextKey.NamesExhausted] = "所有带编号的 Markdown 文件夹名称均已被占用",
        [MarkdownExportTextKey.CleanupFailed] = "无法删除未完成的 Markdown 文件：{0}",
        [MarkdownExportTextKey.Help] = "将每页的图片和文本保存到新文件夹；使用 PDF 图片设置；取消会删除未完成的文件"
    };
}
