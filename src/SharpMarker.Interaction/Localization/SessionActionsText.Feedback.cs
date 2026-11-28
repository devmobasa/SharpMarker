namespace SharpMarker.Interaction.Localization;

public abstract partial class SessionActionsText
{
    public abstract string Unavailable { get; }
}

public sealed partial class EnglishSessionActionsText
{
    public override string Unavailable { get; }
}
