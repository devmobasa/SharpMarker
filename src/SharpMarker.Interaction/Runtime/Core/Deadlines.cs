namespace SharpMarker.Interaction.Runtime.Core;

/// <summary>Wake times a surface may or may not have.</summary>
internal static class Deadlines
{
    /// <summary>The sooner of two wake times; an absent one leaves the other.</summary>
    internal static long? Earlier( long? first, long? second )
    {
        if ( first is { } one && second is { } other )
        {
            return Math.Min( one, other );
        }

        return first ?? second;
    }
}
