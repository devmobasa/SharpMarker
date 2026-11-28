namespace SharpMarker.Interaction.Localization;

/// <summary>The font picker's headings, search and loading states.</summary>
public abstract partial class FontPickerText
{
    public abstract string CloseTheFontPickerFirst { get; }

    public abstract string FontPicker { get; }

    public abstract string Monospace { get; }

    public abstract string AllFontsRecentFirst { get; }

    public abstract string SearchInstalledFamilies { get; }

    public abstract string LoadingInstalledFonts { get; }

    public abstract string Recent { get; }
}
