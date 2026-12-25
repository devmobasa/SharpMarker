namespace SharpMarker.Configurator;

public sealed partial class InterfaceText
{
    public static InterfaceText English { get; } = new( )
    {
        InUse = "in use",
        Dark = "Dark",
        Light = "Light",
        Auto = "Auto",
        DefaultAccent = "Default",
        DesktopAccent = "Desktop",
        CustomAccent = "Colour",
        Title = "Interface",
        Description = "The language, theme, accent and motion of the interface.",
        LanguageLabel = "Language / 语言",
        LanguageDescription = "Automatic follows the system language. Choose English or Simplified Chinese.",
        Automatic = "Automatic (system)",
        OverrideExplanation = "When the WAYSCRIBER_LANGUAGE environment variable is set, it takes precedence over this choice.",
        SearchKeywords = "language locale english chinese 中文 语言 简体中文",
        MacPreviewUnavailable = "This Linux integration is unavailable on macOS.",
        ActiveOverrideFormat = "WAYSCRIBER_LANGUAGE is set to \"{0}\", so the saved choice does not apply while it is set."
    };
}
