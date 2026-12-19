namespace SharpMarker.Config;

/// <summary>
/// The British spellings English labels use, each with the American spelling that also finds them. A class of its own, so the table is ready
/// whichever partial file's static initializer builds the commands first.
/// </summary>
public static class Spellings
{
    /// <summary>Each British spelling the labels use, with the American spelling that finds it.</summary>
    public static readonly (string British, string American)[] BritishToAmerican =
    [
        ("colour", "color"), ("centre", "center"), ("behaviour", "behavior")
    ];

    /// <summary>
    /// <paramref name="word"/>, in lower case, with each American spelling in it spelled the British way the labels use, such as "colour:" for
    /// "color:"; the same string when it has none.
    /// </summary>
    public static string British( string word )
    {
        var british = word;
        foreach ( var spelling in BritishToAmerican )
        {
            british = british.Replace( spelling.American, spelling.British, StringComparison.Ordinal );
        }

        return british;
    }
}
