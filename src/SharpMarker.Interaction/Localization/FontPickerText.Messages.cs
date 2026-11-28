namespace SharpMarker.Interaction.Localization;

public abstract partial class FontPickerText
{
    public abstract string NoMatches { get; }

    public abstract string Footer { get; }
}

public sealed partial class EnglishFontPickerText
{
    public override string NoMatches { get; }

    public override string Footer { get; }
}
