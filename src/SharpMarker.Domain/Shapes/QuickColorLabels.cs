namespace SharpMarker.Domain;

/// <summary>User labels stay user text; unnamed keyed colours use the slot's caption, irrespective of its current colour.</summary>
public static class QuickColorLabels
{
    public static string? Resolve( ColorPalette palette, int slot, ColorCaptionsText text )
    {
        if ( palette.Labels is { IsDefaultOrEmpty: false } labels && slot >= 0 && slot < labels.Length &&
             labels[slot].Length > 0 )
        {
            return labels[slot];
        }

        return slot switch
        {
            0 => text.Red,
            1 => text.Green,
            2 => text.Blue,
            3 => text.Yellow,
            4 => text.Orange,
            5 => text.Pink,
            6 => text.White,
            7 => text.Black,
            _ => null
        };
    }
}
