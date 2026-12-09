using Avalonia;
using Avalonia.Styling;
using SharpMarker.Config;
using Tessera;

namespace SharpMarker.Configurator;

/// <summary>
/// The companion windows' design system: Tessera with Wayscriber's tokens. About, Settings and the pickers read every colour, size
/// and control theme from this one kit, so the windows match and a new look is a change of tokens. Tessera's neutral dark appearance
/// already uses the overlay chrome's blue hue for its accent, at a lightness where white button text passes WCAG AA.
/// </summary>
internal static class CompanionTheme
{
    /// <summary>
    /// The step the companion windows' own layouts use, two of Tessera's 4-pixel grid steps. Spacing inside the kit's controls comes
    /// from <see cref="Metrics"/>.
    /// </summary>
    internal const double Unit = 8;

    /// <summary>
    /// Motion stays reduced until the desktop's reduced-motion preference reaches the companion windows; state changes are then
    /// immediate, as they were before Tessera, and headless frames never catch a transition halfway.
    /// </summary>
    private static readonly TesseraKit Dark = new( NeutralTokens.Dark with { Name = BuildInfo.ProductName, Motion = TesseraMotion.Reduced } );

    private static readonly Lazy<TesseraKit> Light = new( ( ) =>
        new TesseraKit( NeutralTokens.Light with { Name = BuildInfo.ProductName, Motion = TesseraMotion.Reduced } ) );

    internal static TesseraKit Kit => Application.Current?.RequestedThemeVariant == ThemeVariant.Light ? Light.Value : Dark;

    internal static TesseraBrushes Brushes => Kit.Brushes;

    internal static TesseraTypography Type => Kit.Type;

    internal static TesseraMetrics Metrics => Kit.Metrics;
}
