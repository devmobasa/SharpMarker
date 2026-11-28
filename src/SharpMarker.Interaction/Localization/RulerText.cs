namespace SharpMarker.Interaction.Localization;

/// <summary>The measuring tool's hints and refusal.</summary>
public abstract class RulerText
{
    public abstract string CloseTheRulerFirst { get; }

    public abstract string MeasureHint { get; }

    public abstract string MeasureAgainHint { get; }
}
