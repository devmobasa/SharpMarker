namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishCommandPanelText
{
    private static readonly IReadOnlyDictionary<MarkdownTextKey, string> MarkdownCaptions = new Dictionary<MarkdownTextKey, string>
    {
        [MarkdownTextKey.Empty] = "There is no text to copy",
        [MarkdownTextKey.CopiedOne] = "Copied {0} text item as Markdown",
        [MarkdownTextKey.CopiedMany] = "Copied {0} text items as Markdown",
        [MarkdownTextKey.Help] = "Copy selected text, or the whole page when nothing is selected; notes and attached callouts become lists"
    };

    private static readonly IReadOnlyDictionary<MarkdownExportTextKey, string> MarkdownExportCaptions = new Dictionary<MarkdownExportTextKey, string>
    {
        [MarkdownExportTextKey.PageLabel] = "Page {0}",
        [MarkdownExportTextKey.Saved] = "Saved board as Markdown: {0}",
        [MarkdownExportTextKey.Failed] = "The board could not be saved as Markdown: {0}",
        [MarkdownExportTextKey.DurabilityUnconfirmed] = "The Markdown folder was saved, but its durability could not be confirmed: {0}",
        [MarkdownExportTextKey.Disabled] = "Markdown export is disabled in config.",
        [MarkdownExportTextKey.NamesExhausted] = "All numbered Markdown folder names are taken",
        [MarkdownExportTextKey.CleanupFailed] = "Unfinished Markdown files could not be removed: {0}",
        [MarkdownExportTextKey.Help] = "Save every page's picture and text in a new folder; uses PDF picture settings; Cancel removes unfinished files"
    };
}
