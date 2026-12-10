namespace SharpMarker.Interaction.Commands;

public static class CommandNameMatch
{
    private static int SuggestionQuality( string query, string candidate )
    {
        var token = FuzzyMatch.Fold( query ).Scalars;
        var caption = FuzzyMatch.Fold( candidate );
        if ( FuzzyMatch.TryFindTypo( token, caption, out _, out _ ) )
        {
            return FuzzyMatch.FullQuality;
        }

        if ( token.Length is < FuzzyMatch.SubsequenceMinimumScalars or > FuzzyMatch.SubsequenceMaximumScalars )
        {
            return FuzzyMatch.NoMatch;
        }

        Span<int> scratch = stackalloc int[FuzzyMatch.ScratchLength];

        return FuzzyMatch.Subsequence( token, caption.Scalars, scratch );
    }

    public static int? Score( string query, string name )
    {
        var candidate = name
            .TrimStart( '-' )
            .Replace( '_', '-' );

        // Keep word boundaries for a partial command like "freez". Also score the whole identifier for errors across separators.
        var words = SuggestionQuality( query, candidate );
        var whole = SuggestionQuality( Flatten( query ), Flatten( candidate ) );

        var best = Math.Max( words, whole );

        return best == FuzzyMatch.NoMatch ? null : best;
    }

    private static string Flatten( string name ) => name
        .Replace( "-", "", StringComparison.Ordinal )
        .Replace( "_", "", StringComparison.Ordinal );
}
