namespace SharpMarker.Interaction.Widgets;

/// <summary>
/// The shared panel grid (8 px rhythm). Rows are 32 px tall; labels start <see cref="TextInset"/> into a row, and values,
/// slider tracks, swatches, chips and segments start at <see cref="ValueColumn"/>, so every section lines up.
/// </summary>
public static class PanelGrid
{
    public const float RowHeight = 32;

    public const float SectionHeight = 32;

    public const float TextInset = 8;

    public const float ValueColumn = 84;

    /// <summary>The value text and number entry at the right end of an inline slider.</summary>
    public const float ValueWidth = 48;

    public const float ChipSize = 28;

    /// <summary>A colour field's swatch, at the value column.</summary>
    public const float SwatchSize = 20;

    /// <summary>Where a colour field's hex value starts, after its swatch.</summary>
    public const float ColorText = ValueColumn + SwatchSize + 8;

    public const float ChipGap = 4;
}
