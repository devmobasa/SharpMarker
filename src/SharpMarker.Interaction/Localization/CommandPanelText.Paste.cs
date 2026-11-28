namespace SharpMarker.Interaction.Localization;

public enum CanvasPasteTextKey
{
    Empty, Unusable, TextLimit, NoteLimit, PasteHelp, NotesHelp
}

public enum TextListKey
{
    NoText, TooLong, TypingHelp, ContinuationHelp, ToggleHelp
}

public abstract partial class CommandPanelText
{
    public IReadOnlyDictionary<CanvasPasteTextKey, string> Paste { get; }

    public IReadOnlyDictionary<TextListKey, string> Lists { get; }
}
