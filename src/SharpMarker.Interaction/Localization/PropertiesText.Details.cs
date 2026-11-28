namespace SharpMarker.Interaction.Localization;

public abstract partial class PropertiesText
{
    public abstract string VisualOnlyHint { get; }
}

public sealed partial class EnglishPropertiesText
{
    public override string VisualOnlyHint { get; }
}
