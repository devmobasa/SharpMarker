namespace SharpMarker.Interaction.Localization;

public abstract partial class BoardEditorText
{
    public abstract string RenameHint { get; }
}

public sealed partial class EnglishBoardEditorText
{
    public override string RenameHint { get; }
}
