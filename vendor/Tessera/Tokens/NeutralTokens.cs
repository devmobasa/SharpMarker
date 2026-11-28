using Avalonia.Media;
using Avalonia.Styling;

namespace Tessera;

/// <summary>
/// Tessera's own unbranded appearances: cool neutral greys on a slight blue hue, one blue accent and status colours of equal
/// lightness. The values are authored in OKLCH, following the structure of Rune's neutral tokens (MIT; see NOTICE).
/// </summary>
public static class NeutralTokens
{
    public static TesseraTokens Dark { get; } = new( "Neutral dark", ThemeVariant.Dark, DarkPalette( ), Typography( ), new( ), new( ) );

    public static TesseraTokens Light { get; } = new( "Neutral light", ThemeVariant.Light, LightPalette( ), Typography( ), new( ), new( ) );

    /// <summary>
    /// The scale in Noto Sans where it is installed, as on most Linux desktops, then each platform's interface font, with the system
    /// monospace alias, which the desktop resolves to the person's own choice. The weights are ones these families ship as static
    /// files (400, 500 and 700): Avalonia 12.1 does not apply a variable font's weight axis reliably, and a missing 600 is
    /// synthesised from the medium face.
    /// </summary>
    public static TesseraTypography Typography( ) => new( )
    {
        Family = new FontFamily( "Noto Sans, Segoe UI, SF Pro Text, Helvetica Neue" ),
        Monospace = Monospace( ),
        Display = TokenAdapter.Text( Tokens.NeutralTokens.Type.Display ),
        Title = TokenAdapter.Text( Tokens.NeutralTokens.Type.Title ),
        Body = TokenAdapter.Text( Tokens.NeutralTokens.Type.Body ),
        BodyStrong = TokenAdapter.Text( Tokens.NeutralTokens.Type.BodyStrong ),
        Description = TokenAdapter.Text( Tokens.NeutralTokens.Type.Description ),
        Caption = TokenAdapter.Text( Tokens.NeutralTokens.Type.Caption ),
        Overline = TokenAdapter.Text( Tokens.NeutralTokens.Type.Overline ),
        Code = TokenAdapter.Text( Tokens.NeutralTokens.Type.Code )
    };

    /// <summary>
    /// The platform's monospace font. On Linux this is fontconfig's alias, which resolves to the person's own choice; Avalonia matches an
    /// alias only as a single name, never inside a list of fallbacks.
    /// </summary>
    public static FontFamily Monospace( )
    {
        if ( OperatingSystem.IsMacOS( ) )
        {
            return new FontFamily( "Menlo" );
        }

        if ( OperatingSystem.IsWindows( ) )
        {
            return new FontFamily( "Cascadia Mono, Consolas" );
        }

        return new FontFamily( "monospace" );
    }

    public static TesseraPalette DarkPalette( ) => TokenAdapter.Palette( Tokens.NeutralTokens.DarkPalette( ) );

    public static TesseraPalette LightPalette( ) => TokenAdapter.Palette( Tokens.NeutralTokens.LightPalette( ) );
}
