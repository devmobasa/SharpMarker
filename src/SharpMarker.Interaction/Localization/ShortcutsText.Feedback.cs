namespace SharpMarker.Interaction.Localization;

public abstract partial class ShortcutsText
{
    public abstract string FinishPointer { get; }
}

public sealed partial class EnglishShortcutsText
{
    public override string FinishPointer { get; }
}
