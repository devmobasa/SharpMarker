using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Interface-language captions with readable recovery endonyms.</summary>
public sealed partial class InterfaceText
{
    public required string InUse { get; init; }

    public required string Dark { get; init; }

    public required string Light { get; init; }

    public required string Auto { get; init; }

    public required string DefaultAccent { get; init; }

    public required string DesktopAccent { get; init; }

    public required string CustomAccent { get; init; }

    public required string Title { get; init; }

    public required string Description { get; init; }

    public required string LanguageLabel { get; init; }

    public required string LanguageDescription { get; init; }

    public required string Automatic { get; init; }

    public string EnglishName => UiLanguageNames.EnglishEndonym;

    public string SimplifiedChineseName => UiLanguageNames.SimplifiedChineseEndonym;

    public required string OverrideExplanation { get; init; }

    public required string SearchKeywords { get; init; }

    /// <summary>Replaces a Linux-only settings page in the Mac preview.</summary>
    public required string MacPreviewUnavailable { get; init; }

    public required string ActiveOverrideFormat { get; init; }

    public string ActiveOverride( string language ) => string.Format( CultureInfo.InvariantCulture, ActiveOverrideFormat, language );
}
