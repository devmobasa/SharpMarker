namespace SharpMarker.Config;

/// <summary>Authored Help styling. Null colours retain the corresponding theme tokens.</summary>
public sealed partial record PresentationConfig
{
    public float HelpFontSize { get; init; } = HelpOverlayNames.DefaultFontSize;

    public float HelpLineHeight { get; init; } = HelpOverlayNames.DefaultLineHeight;

    /// <summary>Extra inset around the existing Help content.</summary>
    public float HelpPadding { get; init; }

    public string? HelpBackground { get; init; }

    public string? HelpBorderColor { get; init; }

    public float HelpBorderWidth { get; init; } = HelpOverlayNames.DefaultBorderWidth;

    public string? HelpTextColor { get; init; }
}

public static class HelpOverlayNames
{
    public const string FontSize = "helpFontSize";

    public const string LineHeight = "helpLineHeight";

    public const string Padding = "helpPadding";

    public const string Background = "helpBackground";

    public const string BorderColor = "helpBorderColor";

    public const string BorderWidth = "helpBorderWidth";

    public const string TextColor = "helpTextColor";

    public const float DefaultFontSize = 13;

    public const float DefaultLineHeight = 28;

    public const float DefaultBorderWidth = 1;

    public const float MinimumFontSize = 6;

    public const float MaximumFontSize = 72;

    public const float MinimumLineHeight = 16;

    public const float MaximumLineHeight = 160;

    public const float MaximumPadding = 160;

    public const float MaximumBorderWidth = 20;
}
