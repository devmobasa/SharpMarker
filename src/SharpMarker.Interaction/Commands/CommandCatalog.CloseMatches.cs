using System.Text;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// Commands a query nearly names, for a palette that found nothing: every word matches the command by the search's own rules or one of
/// its captions by <see cref="FuzzyMatch"/>, and at least one word needed the fuzzy rules.
/// </summary>
public sealed partial class CommandCatalog
{
    /// <summary>The most close matches the palette shows.</summary>
    internal const int CloseMatchLimit = 5;

    /// <summary>A typo's quality, out of <see cref="FuzzyMatch.FullQuality"/>.</summary>
    private const int TypoQuality = 90;

    /// <summary>The share of its own quality a subsequence keeps, in percent, so that a typo outranks it.</summary>
    private const int SubsequenceWeightPercent = 85;

    private readonly CommandDef[] _closeCommands = new CommandDef[CloseMatchLimit];

    private readonly CloseMatchRank[] _closeRanks = new CloseMatchRank[CloseMatchLimit];

    /// <summary>
    /// The palette's commands <paramref name="query"/> nearly names, best first and at most <see cref="CloseMatchLimit"/>. None for an
    /// empty query, a query that names a modifier by any name a binding accepts ("ctrl", "control", "option"), punctuation alone or a
    /// word that starts with <c>#</c>.
    /// </summary>
    /// <param name="query">What was typed.</param>
    /// <param name="isOn">Reads a toggle's state by command name, as <see cref="Search"/> does; without it a toggle shows both captions.</param>
    /// <param name="listed">Whether the palette lists a command.</param>
    /// <param name="available">Whether a command can run now; those that can come first.</param>
    /// <returns>A view of a buffer that the next call reuses.</returns>
    internal ReadOnlySpan<CommandDef> CloseMatches( string query, Func<string, bool>? isOn, Func<CommandDef, bool> listed,
        Func<CommandDef, bool> available )
    {
        var tokens = SearchTokens( query );
        if ( !IsCloseMatchQuery( query, tokens ) )
        {
            return [];
        }

        var folded = FoldTokens( tokens );
        var palette = PaletteCommands;
        Span<int> scratch = stackalloc int[FuzzyMatch.ScratchLength];
        var count = 0;
        for ( var index = 0; index < palette.Length; index++ )
        {
            var command = palette[index];
            if ( !listed( command ) || !TryRank( tokens, folded, CachedSearch( command, isOn ), scratch, out var rank ) )
            {
                continue;
            }

            count = InsertCloseMatch( count, command, rank with { Available = available( command ), Order = index } );
        }

        return _closeCommands.AsSpan( 0, count );
    }

    private static bool IsCloseMatchQuery( string query, string[] tokens ) =>
        tokens.Length > 0 && !tokens.Any( KeybindingSyntax.IsModifierName ) && !tokens.Any( IsColourWord ) && HasLetterOrDigit( query );

    private static bool IsColourWord( string token ) => token.StartsWith( LocalNames.Hash );

    private static bool HasLetterOrDigit( string query )
    {
        foreach ( var rune in query.EnumerateRunes( ) )
        {
            if ( Rune.IsLetterOrDigit( rune ) )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Each word's folded scalars, or null for a word the fuzzy rules cannot match.</summary>
    private static int[]?[] FoldTokens( string[] tokens )
    {
        var folded = new int[]?[tokens.Length];
        for ( var index = 0; index < tokens.Length; index++ )
        {
            var scalars = FuzzyMatch.Fold( tokens[index] ).Scalars;
            if ( FuzzyMatch.IsEligible( tokens[index] ) && scalars.Length >= FuzzyMatch.SubsequenceMinimumScalars )
            {
                folded[index] = scalars;
            }
        }

        return folded;
    }

    /// <summary>How the command ranks as a close match, or false when it is not one.</summary>
    private static bool TryRank( string[] tokens, int[]?[] folded, SearchData data, Span<int> scratch, out CloseMatchRank rank )
    {
        rank = default;
        var literal = 0;
        var fuzzy = 0;
        var onShown = 0;
        var qualities = 0;
        for ( var index = 0; index < tokens.Length; index++ )
        {
            if ( MatchesToday( tokens[index], data ) )
            {
                literal++;

                continue;
            }

            if ( folded[index] is not { } token )
            {
                return false;
            }

            var quality = BestQuality( token, data.Captions, scratch, out var shown );
            if ( quality == FuzzyMatch.NoMatch )
            {
                return false;
            }

            fuzzy++;
            onShown += shown ? 1 : 0;
            qualities += quality;
        }

        rank = new( false, literal, onShown, qualities, 0 );

        return fuzzy > 0;
    }

    /// <summary>The word reaches one of the search's own tiers on the command.</summary>
    private static bool MatchesToday( string token, SearchData data )
    {
        foreach ( var label in data.Labels )
        {
            if ( TokenScore( token, false, label.Text, label.Words, data.Keywords, data.Shortcut ) > 0 )
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The word's best quality over the captions, and whether it matched the caption the row shows.</summary>
    private static int BestQuality( int[] token, CloseCaption[] captions, Span<int> scratch, out bool shown )
    {
        var best = FuzzyMatch.NoMatch;
        shown = false;
        foreach ( var caption in captions )
        {
            var quality = CaptionQuality( token, caption.Text, scratch );
            if ( quality == FuzzyMatch.NoMatch )
            {
                continue;
            }

            shown |= caption.Shown;
            best = Math.Max( best, quality );
        }

        return best;
    }

    /// <summary>The better of the word's rules on one caption; a typo always beats a subsequence.</summary>
    private static int CaptionQuality( int[] token, FoldedText caption, Span<int> scratch )
    {
        if ( FuzzyMatch.TryFindTypo( token, caption, out _, out _ ) )
        {
            return TypoQuality;
        }

        var quality = FuzzyMatch.Subsequence( token, caption.Scalars, scratch );

        return quality == FuzzyMatch.NoMatch ? quality : quality * SubsequenceWeightPercent / FuzzyMatch.FullQuality;
    }

    /// <summary>Puts the command in its place among the best kept so far, dropping the one pushed past the limit.</summary>
    private int InsertCloseMatch( int count, CommandDef command, CloseMatchRank rank )
    {
        var at = count;
        while ( at > 0 && rank.Precedes( _closeRanks[at - 1] ) )
        {
            at--;
        }

        if ( at >= CloseMatchLimit )
        {
            return count;
        }

        for ( var move = Math.Min( count, CloseMatchLimit - 1 ); move > at; move-- )
        {
            _closeRanks[move] = _closeRanks[move - 1];
            _closeCommands[move] = _closeCommands[move - 1];
        }

        _closeRanks[at] = rank;
        _closeCommands[at] = command;

        return Math.Min( count + 1, CloseMatchLimit );
    }

    /// <summary>A caption a command is matched against fuzzily, and whether it is the one its row shows.</summary>
    private readonly record struct CloseCaption( FoldedText Text, bool Shown );

    /// <summary>
    /// The row's caption, then the hidden ones: the label, the English label and a toggle's English caption for its state. Without a
    /// state reader, a toggle's captions for both states count.
    /// </summary>
    private static CloseCaption[] CloseCaptions( CommandDef command, Func<string, bool>? isOn )
    {
        var captions = new List<CloseCaption>( );
        var shown = command.Toggle is { } toggle ? ToggleCaptions( toggle, command.Name, isOn ) : [command.Label];
        foreach ( var caption in shown )
        {
            TryAddCaption( captions, caption, shown: true );
        }

        TryAddCaption( captions, command.Label, shown: false );
        TryAddCaption( captions, command.Specification.Label, shown: false );
        var english = command.Specification.Toggle is { } labels ? ToggleCaptions( labels, command.Name, isOn ) : [];
        foreach ( var caption in english )
        {
            TryAddCaption( captions, caption, shown: false );
        }

        return [.. captions];
    }

    private static string[] ToggleCaptions( ToggleLabels toggle, string name, Func<string, bool>? isOn ) =>
        isOn is null ? [toggle.WhileOff, toggle.WhileOn] : [toggle.For( isOn( name ) )];

    private static void TryAddCaption( List<CloseCaption> captions, string caption, bool shown )
    {
        var text = FuzzyMatch.Fold( caption );
        if ( text.Scalars.Length == 0 || captions.Exists( known => known.Text.Scalars.AsSpan( ).SequenceEqual( text.Scalars ) ) )
        {
            return;
        }

        captions.Add( new( text, shown ) );
    }
}

/// <summary>
/// How a close match ranks: one that can run first, then the one more of whose words the search's own rules match, then the one more of
/// whose words matched the shown caption fuzzily, then the higher sum of fuzzy qualities, then catalogue order.
/// </summary>
internal readonly record struct CloseMatchRank( bool Available, int Literal, int Shown, int Quality, int Order )
{
    internal bool Precedes( CloseMatchRank other )
    {
        if ( Available != other.Available )
        {
            return Available;
        }

        if ( Literal != other.Literal )
        {
            return Literal > other.Literal;
        }

        if ( Shown != other.Shown )
        {
            return Shown > other.Shown;
        }

        if ( Quality != other.Quality )
        {
            return Quality > other.Quality;
        }

        return Order < other.Order;
    }
}

file static class LocalNames
{
    internal const char Hash = '#';
}
