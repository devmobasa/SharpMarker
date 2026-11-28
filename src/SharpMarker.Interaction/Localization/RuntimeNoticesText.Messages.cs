namespace SharpMarker.Interaction.Localization;

public abstract partial class RuntimeNoticesText
{
    public abstract string MeasureOutputChanged { get; }
}

public sealed partial class EnglishRuntimeNoticesText
{
    public override string MeasureOutputChanged { get; }
}
