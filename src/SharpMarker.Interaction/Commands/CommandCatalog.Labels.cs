using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// The labels the palette searches and the parts of a shown label a query matched. Both follow one set of rules: a query word matches a
/// label at its start, at the start of one of its words, at any CJK character when the word itself starts with one, or anywhere in it.
/// </summary>
public sealed partial class CommandCatalog
{
    /// <summary>
    /// <paramref name="label"/> in pieces, with the parts the words of <paramref name="query"/> match by the palette's label rules emphasised:
    /// every word start where a word matches, or else its first match anywhere. Empty when no word matches the label itself, as when the
    /// search found the command by its category, keywords, aliases, other language or keys.
    /// </summary>
    /// <param name="label">The label the row paints.</param>
    /// <param name="query">What was typed.</param>
    /// <param name="close">
    /// The row is a close match, which the query names only nearly: a word with no literal match is marked where it nearly matches the
    /// label, if it does there and not only in a hidden caption.
    /// </param>
    public static ImmutableArray<LabelRun> Emphasis( string label, string query, bool close = false )
    {
        var tokens = SearchTokens( query );
        if ( tokens.Length == 0 || IsShortcutQuery( tokens ) || query.Trim( ) is { Length: 1 } single && char.IsAsciiLetter( single[0] ) )
        {
            return [];
        }

        // Lowercasing keeps every UTF-16 position; a label it would reshape is shown plain.
        var lower = label.ToLowerInvariant( );
        if ( lower.Length != label.Length )
        {
            return [];
        }

        var marked = new bool[label.Length];
        var matched = false;
        foreach ( var token in tokens )
        {
            matched |= TryMarkToken( lower, token, marked ) || close && TryMarkCloseToken( label, token, marked );
        }

        if ( close )
        {
            WidenToGraphemes( label, marked );
        }

        return matched ? Runs( label, marked ) : [];
    }

    /// <summary>
    /// The words of <paramref name="text"/> as the search compares them, with American spellings spelled the British way the labels use, so that
    /// "color" finds, ranks and marks "Colour" just as "colour" does.
    /// </summary>
    private static string[] SearchTokens( string text )
    {
        var tokens = Tokens( text );
        for ( var index = 0; index < tokens.Length; index++ )
        {
            tokens[index] = Spellings.British( tokens[index] );
        }

        return tokens;
    }

    /// <summary>Marks where <paramref name="token"/> matches the label: each word start it begins, or else its first match anywhere.</summary>
    private static bool TryMarkToken( string label, string token, bool[] marked )
    {
        var first = -1;
        var found = false;
        for ( var at = label.IndexOf( token, StringComparison.Ordinal ); at >= 0; at = label.IndexOf( token, at + 1, StringComparison.Ordinal ) )
        {
            if ( !IsWholeScalars( label, at, token.Length ) )
            {
                continue;
            }

            if ( first < 0 )
            {
                first = at;
            }

            if ( StartsLabelWord( label, token, at ) )
            {
                Array.Fill( marked, true, at, token.Length );
                found = true;
            }
        }

        if ( !found && first >= 0 )
        {
            Array.Fill( marked, true, first, token.Length );
            found = true;
        }

        return found;
    }

    /// <summary>
    /// A match starts a word of the label as the search splits it, or, for a word that starts with a CJK character, any CJK character: the
    /// same mid-phrase rule as <see cref="CjkSearch.HasWordPrefix"/>.
    /// </summary>
    private static bool StartsLabelWord( string label, string token, int at ) =>
        at == 0 || IsWordSeparator( label[at - 1] ) || CjkSearch.IsWordStart( token, 0 ) && CjkSearch.IsWordStart( label, at );

    private static bool IsWordSeparator( char character ) => char.IsWhiteSpace( character ) || character is '+' or '/';

    private static bool IsWholeScalars( string label, int start, int length ) =>
        !char.IsLowSurrogate( label[start] ) && (start + length == label.Length || !char.IsLowSurrogate( label[start + length] ));

    private static ImmutableArray<LabelRun> Runs( string label, bool[] marked )
    {
        var runs = ImmutableArray.CreateBuilder<LabelRun>( );
        var start = 0;
        for ( var index = 1; index <= label.Length; index++ )
        {
            if ( index == label.Length || marked[index] != marked[start] )
            {
                runs.Add( new( label[start..index], marked[start] ) );
                start = index;
            }
        }

        return runs.ToImmutable( );
    }

    private readonly record struct SearchLabel( string Text, string[] Words );

    /// <summary>The labels a command is searched by: its label, its English label and, for a toggle, the labels <see cref="StateLabels"/> shows.</summary>
    private static SearchLabel[] SearchLabels( CommandDef command, Func<string, bool>? isOn )
    {
        var labels = new List<SearchLabel>( );
        TryAddLabel( labels, command.Label );
        TryAddLabel( labels, command.Specification.Label );
        foreach ( var label in StateLabels( command, isOn, current: true ) )
        {
            TryAddLabel( labels, label );
        }

        return [.. labels];
    }

    private static void TryAddLabel( List<SearchLabel> labels, string label )
    {
        var text = label.ToLowerInvariant( );
        if ( text.Length == 0 || labels.Exists( known => known.Text == text ) )
        {
            return;
        }

        labels.Add( new( text, Tokens( text ) ) );
    }

    /// <summary>A toggle's labels for the state it is not in, searched as aliases, so that "hide" still finds a hidden status bar's row.</summary>
    private static string OtherStateLabels( CommandDef command, Func<string, bool>? isOn ) => string.Join( ' ', StateLabels( command, isOn, current: false ) );

    /// <summary>
    /// A toggle's labels, selected and English, for the state it is in (<paramref name="current"/>) or for the other one. Without a way to
    /// read the state, both states count as current.
    /// </summary>
    private static IEnumerable<string> StateLabels( CommandDef command, Func<string, bool>? isOn, bool current )
    {
        if ( command is { Toggle: null, Specification.Toggle: null } )
        {
            return [];
        }

        if ( isOn is null )
        {
            return current ? BothStates( command ) : [];
        }

        var state = isOn( command.Name ) == current;

        return Languages( command )
            .Select( labels => labels.For( state ) );
    }

    private static IEnumerable<string> BothStates( CommandDef command ) => Languages( command )
        .SelectMany( labels => new[] { labels.WhileOff, labels.WhileOn } );

    private static IEnumerable<ToggleLabels> Languages( CommandDef command ) => new[] { command.Toggle, command.Specification.Toggle }
        .OfType<ToggleLabels>( );

    /// <summary>
    /// The extra score of a label that is the whole query, ignoring the ellipsis a step's label ends with, so that "Colour" puts Colour… above
    /// Colour: Red, whose label only starts with it. A loop over spans, so that searching allocates nothing for it.
    /// </summary>
    private static int ExactLabelBonus( SearchLabel[] labels, string phrase )
    {
        foreach ( var label in labels )
        {
            if ( label.Text
                .AsSpan( )
                .TrimEnd( LabelSearchNames.Ellipsis )
                .SequenceEqual( phrase ) )
            {
                return LabelSearchNames.ExactLabelScore;
            }
        }

        return 0;
    }
}

file static class LabelSearchNames
{
    internal const char Ellipsis = '…';

    /// <summary>Above any sum of the scores of the query's words, so a label that is the whole query always comes first.</summary>
    internal const int ExactLabelScore = 10_000;
}
