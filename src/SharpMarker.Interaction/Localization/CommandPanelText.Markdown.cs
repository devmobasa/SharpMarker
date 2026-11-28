namespace SharpMarker.Interaction.Localization;

public enum MarkdownExportTextKey
{
    Saved, Failed, DurabilityUnconfirmed, Disabled, NamesExhausted, CleanupFailed, Help, PageLabel
}

public enum MarkdownTextKey
{
    Empty, CopiedOne, CopiedMany, Help
}

public abstract partial class CommandPanelText
{
    public IReadOnlyDictionary<MarkdownTextKey, string> Markdown { get; }

    public IReadOnlyDictionary<MarkdownExportTextKey, string> MarkdownExport { get; }
}
