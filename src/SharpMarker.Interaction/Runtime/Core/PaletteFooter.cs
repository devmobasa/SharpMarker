namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>An action the palette's footer names with its key.</summary>
internal enum PaletteHint
{
    Run,
    Choose,
    Rebind,
    Back,
    Close,
    ShowSetting
}

/// <summary>What the palette's footer says: an optional lead such as why the chosen row cannot run, an optional first action and the last.</summary>
internal readonly record struct PaletteFooterParts( string? Lead, PaletteHint? First, PaletteHint Last )
{
    /// <summary>A row's footer leads with Run or Choose, unless the row cannot run, when the reason takes their place.</summary>
    internal static PaletteFooterParts ForRow( string? reason, bool choose, PaletteHint last )
    {
        if ( reason is not null )
        {
            return new( reason, null, last );
        }

        return new( null, choose ? PaletteHint.Choose : PaletteHint.Run, last );
    }
}
