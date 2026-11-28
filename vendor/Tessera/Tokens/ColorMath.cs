using Avalonia.Media;

namespace Tessera;

/// <summary>The shared colour arithmetic, adapted to the kit's public Avalonia API.</summary>
public static class ColorMath
{
    public static Color Oklch( double lightness, double chroma, double hue, double alpha = 1 ) =>
        TokenAdapter.Color( Tokens.ColorMath.Oklch( lightness, chroma, hue, alpha ) );

    public static Color WithAlpha( Color color, double alpha ) => TokenAdapter.Color( Tokens.ColorMath.WithAlpha( TokenAdapter.Color( color ), alpha ) );

    public static Color Over( Color top, Color bottom ) =>
        TokenAdapter.Color( Tokens.ColorMath.Over( TokenAdapter.Color( top ), TokenAdapter.Color( bottom ) ) );

    public static double ContrastRatio( Color foreground, Color background ) =>
        Tokens.ColorMath.ContrastRatio( TokenAdapter.Color( foreground ), TokenAdapter.Color( background ) );

    public static double Luminance( Color color ) => Tokens.ColorMath.Luminance( TokenAdapter.Color( color ) );
}
