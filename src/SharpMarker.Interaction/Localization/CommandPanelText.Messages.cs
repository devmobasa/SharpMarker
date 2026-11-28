namespace SharpMarker.Interaction.Localization;

public abstract partial class CommandPanelText
{
    public abstract string NoMatches { get; }
}

public sealed partial class EnglishCommandPanelText
{
    public override string NoMatches { get; }
}
