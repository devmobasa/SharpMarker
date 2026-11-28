namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseCommandPanelText
{
    private static readonly IReadOnlyDictionary<CanvasPasteTextKey, string> PasteCaptions = new Dictionary<CanvasPasteTextKey, string>
    {
        [CanvasPasteTextKey.Empty] = "剪贴板没有可粘贴的非空文本",
        [CanvasPasteTextKey.Unusable] = "无法粘贴剪贴板中的文本",
        [CanvasPasteTextKey.TextLimit] = "文本超过每个文本框 {0} 个字符的上限；未粘贴任何内容",
        [CanvasPasteTextKey.NoteLimit] = "粘贴为便签最多接受 {0} 张便签；未粘贴任何内容",
        [CanvasPasteTextKey.PasteHelp] = "粘贴对象、图像或纯文本；输入时粘贴到文本框中",
        [CanvasPasteTextKey.NotesHelp] = "每个非空行生成一张便签；移除列表标记，保留复选框状态"
    };

    private static readonly IReadOnlyDictionary<TextListKey, string> ListCaptions = new Dictionary<TextListKey, string>
    {
        [TextListKey.NoText] = "请选择文本框或便签以切换复选框",
        [TextListKey.TooLong] = "文本已接近字符上限，无法添加复选框",
        [TextListKey.TypingHelp] = "输入 - 或 * 后按空格生成项目符号，输入 [ ] 或 [x] 后按空格生成复选框。Ctrl+Z 恢复原始标记",
        [TextListKey.ContinuationHelp] = "Shift+Enter 继续列表，空项目则结束列表。Enter 完成文本。仅使用纯文本，不支持悬挂缩进或点击勾选",
        [TextListKey.ToggleHelp] = "切换光标所在行的复选框；选中文本框或便签时，按对象统一切换所有复选框，无复选框时为每个非空行添加复选框"
    };
}
