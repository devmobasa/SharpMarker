namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCommandPanelText
{
    private static readonly IReadOnlyDictionary<TextFormattingKey, string> FormattingCaptions = new Dictionary<TextFormattingKey, string>
    {
        [TextFormattingKey.Light] = "细体",
        [TextFormattingKey.Regular] = "常规",
        [TextFormattingKey.Medium] = "中等",
        [TextFormattingKey.Semibold] = "半粗体",
        [TextFormattingKey.Bold] = "粗体",
        [TextFormattingKey.Black] = "特粗体",
        [TextFormattingKey.Title] = "文本",
        [TextFormattingKey.Keys] = "输入时 Ctrl+B / Ctrl+I",
        [TextFormattingKey.Action] = "粗体 / 斜体",
        [TextFormattingKey.WholeBox] = "样式应用于整个文本框。"
    };
}
