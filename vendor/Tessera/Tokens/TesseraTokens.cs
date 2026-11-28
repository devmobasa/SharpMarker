using Avalonia.Styling;

namespace Tessera;

/// <summary>
/// One appearance of the design system: its palette, type scale, metrics and motion. An application supplies one per appearance
/// it offers, or starts from <see cref="NeutralTokens"/> and replaces the parts that carry its brand.
/// </summary>
/// <param name="Variant">The Fluent variant the kit's controls sit on, so controls Tessera does not template match it.</param>
public sealed record TesseraTokens(
    string Name,
    ThemeVariant Variant,
    TesseraPalette Palette,
    TesseraTypography Type,
    TesseraMetrics Metrics,
    TesseraMotion Motion );
