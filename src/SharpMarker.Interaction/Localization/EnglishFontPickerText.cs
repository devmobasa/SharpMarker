namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishFontPickerText : FontPickerText
{
    public EnglishFontPickerText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        NoMatches = transform( "No fonts match · Backspace to change the search" );
        Footer = transform( "↑↓ Choose · Tab Monospace · Enter Apply · Esc Cancel" );
        CloseTheFontPickerFirst = transform( "Close the font picker first" );
        FontPicker = transform( "Font picker" );
        Monospace = transform( "Monospace" );
        AllFontsRecentFirst = transform( "All fonts · recent first" );
        SearchInstalledFamilies = transform( "Search installed families…" );
        LoadingInstalledFonts = transform( "Loading installed fonts…" );
        Recent = transform( "Recent" );
    }

    public override string CloseTheFontPickerFirst { get; }

    public override string FontPicker { get; }

    public override string Monospace { get; }

    public override string AllFontsRecentFirst { get; }

    public override string SearchInstalledFamilies { get; }

    public override string LoadingInstalledFonts { get; }

    public override string Recent { get; }
}
