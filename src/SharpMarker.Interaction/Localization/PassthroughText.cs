namespace SharpMarker.Interaction.Localization;

/// <summary>The passthrough chip and its states.</summary>
public abstract class PassthroughText
{
    public abstract string Draw { get; }

    public abstract string Pass { get; }

    public abstract string Drawing { get; }

    public abstract string PassThrough { get; }

    public abstract string DrawingHeld { get; }

    public abstract string DrawingOneStroke { get; }

    public abstract string ClicksReachTheDesktop { get; }
}
