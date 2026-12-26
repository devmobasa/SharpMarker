namespace SharpMarker.Architecture.Tests;

/// <summary>Evaluates the subset of VSTest <c>--filter</c> expressions used to partition sharded jobs in <c>validate.yml</c>.</summary>
internal static class ValidateWorkflowFilter
{
    private const string FqnContains = "FullyQualifiedName~";

    private const string FqnEquals = "FullyQualifiedName=";

    private const string FqnNotContains = "FullyQualifiedName!~";

    private const string FqnNotEquals = "FullyQualifiedName!=";

    public static bool Matches( string expression, string fullyQualifiedName )
    {
        var index = 0;
        var result = ParseOr( expression, fullyQualifiedName, ref index );
        SkipWhitespace( expression, ref index );
        if ( index != expression.Length )
        {
            throw new InvalidOperationException( $"Unexpected trailing filter text at index {index}: '{expression[index..]}'" );
        }

        return result;
    }

    private static bool ParseOr( string expression, string candidate, ref int index )
    {
        var value = ParseAnd( expression, candidate, ref index );
        while ( MatchChar( expression, ref index, '|' ) )
        {
            value |= ParseAnd( expression, candidate, ref index );
        }

        return value;
    }

    private static bool ParseAnd( string expression, string candidate, ref int index )
    {
        var value = ParseTerm( expression, candidate, ref index );
        while ( MatchChar( expression, ref index, '&' ) )
        {
            value &= ParseTerm( expression, candidate, ref index );
        }

        return value;
    }

    private static bool ParseTerm( string expression, string candidate, ref int index )
    {
        if ( MatchChar( expression, ref index, '(' ) )
        {
            var inner = ParseOr( expression, candidate, ref index );
            if ( !MatchChar( expression, ref index, ')' ) )
            {
                throw new InvalidOperationException( $"Unclosed '(' in filter: '{expression}'" );
            }

            return inner;
        }

        return ParsePredicate( expression, candidate, ref index );
    }

    private static bool ParsePredicate( string expression, string candidate, ref int index )
    {
        SkipWhitespace( expression, ref index );
        var start = index;
        while ( index < expression.Length && expression[index] is not ('|' or '&' or ')' or '(') )
        {
            index++;
        }

        var token = expression[start..index].Trim( );
        if ( token.StartsWith( FqnContains, StringComparison.Ordinal ) )
        {
            return candidate.Contains( token[FqnContains.Length..], StringComparison.OrdinalIgnoreCase );
        }

        if ( token.StartsWith( FqnNotContains, StringComparison.Ordinal ) )
        {
            return !candidate.Contains( token[FqnNotContains.Length..], StringComparison.OrdinalIgnoreCase );
        }

        if ( token.StartsWith( FqnEquals, StringComparison.Ordinal ) )
        {
            return string.Equals( candidate.TrimEnd( '.' ), token[FqnEquals.Length..], StringComparison.OrdinalIgnoreCase );
        }

        if ( token.StartsWith( FqnNotEquals, StringComparison.Ordinal ) )
        {
            return !string.Equals( candidate.TrimEnd( '.' ), token[FqnNotEquals.Length..], StringComparison.OrdinalIgnoreCase );
        }

        throw new InvalidOperationException( $"Unsupported filter predicate in shard expression: '{token}'" );
    }

    private static bool MatchChar( string expression, ref int index, char expected )
    {
        SkipWhitespace( expression, ref index );
        if ( index < expression.Length && expression[index] == expected )
        {
            index++;

            return true;
        }

        return false;
    }

    private static void SkipWhitespace( string expression, ref int index )
    {
        while ( index < expression.Length && char.IsWhiteSpace( expression[index] ) )
        {
            index++;
        }
    }
}
