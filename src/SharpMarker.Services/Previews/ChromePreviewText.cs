using SharpMarker.Interaction.Localization;

namespace SharpMarker.Services.Previews;

/// <summary>Selected overlay text for previews, without exposing Interaction to the companion.</summary>
public abstract class ChromePreviewText
{
    internal abstract UiText Snapshot { get; }
}

public sealed class EnglishChromePreviewText : ChromePreviewText
{
    internal override UiText Snapshot => UiText.English;
}

public sealed class SimplifiedChineseChromePreviewText : ChromePreviewText
{
    internal override UiText Snapshot => UiText.SimplifiedChinese;
}
