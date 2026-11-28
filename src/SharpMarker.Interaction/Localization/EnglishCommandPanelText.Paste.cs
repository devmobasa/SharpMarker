namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishCommandPanelText
{
    private static readonly IReadOnlyDictionary<CanvasPasteTextKey, string> PasteCaptions = new Dictionary<CanvasPasteTextKey, string>
    {
        [CanvasPasteTextKey.Empty] = "The clipboard has no non-empty text to paste",
        [CanvasPasteTextKey.Unusable] = "The clipboard text cannot be pasted",
        [CanvasPasteTextKey.TextLimit] = "Text exceeds the limit of {0} characters per box; nothing was pasted",
        [CanvasPasteTextKey.NoteLimit] = "Paste as notes accepts at most {0} notes; nothing was pasted",
        [CanvasPasteTextKey.PasteHelp] = "Paste objects, images or plain text; while typing, paste into the text box",
        [CanvasPasteTextKey.NotesHelp] = "One note per non-empty line; list markers are removed and checkboxes keep their state"
    };

    private static readonly IReadOnlyDictionary<TextListKey, string> ListCaptions = new Dictionary<TextListKey, string>
    {
        [TextListKey.NoText] = "Select text boxes or notes to toggle checkboxes",
        [TextListKey.TooLong] = "There is no room for a checkbox within the text limit",
        [TextListKey.TypingHelp] = "Type - or * then Space for bullets; [ ] or [x] then Space for checkboxes. Ctrl+Z restores the typed marker",
        [TextListKey.ContinuationHelp] = "Shift+Enter continues a list, or ends an empty item. Enter finishes text. " +
            "Plain text: no hanging indent or click to tick",
        [TextListKey.ToggleHelp] = "Toggle the caret line's checkbox; selected text and notes toggle all boxes per shape, or add boxes to non-empty lines"
    };
}
