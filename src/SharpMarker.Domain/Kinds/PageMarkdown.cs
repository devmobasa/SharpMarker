using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace SharpMarker.Domain.Kinds;

public sealed record MarkdownPage( string Text, int ItemCount );

/// <summary>Formats a page's authored text, independently of clipboard or file export.</summary>
public static class PageMarkdown
{
    private const string LineBreak = "\n";

    private const string ParagraphBreak = "\n\n";

    private const string HardBreakSpaces = "  ";

    private const string NotePrefix = "- ";

    private const string HeadingPrefix = "## ";

    private const string NumberSuffix = ". ";

    private const string BoldNumberPrefix = NotePrefix + "**";

    private const string BoldNumberSuffix = ".** ";

    private const int MaximumOrderedNumber = 999_999_999;

    /// <summary>
    /// An empty selection means the page; callers exporting a board can omit the copy-only page heading. A text under a Secure or Black-out
    /// redaction becomes <paramref name="hiddenText"/>, or is left out without one, and a callout under one numbers nothing.
    /// </summary>
    public static MarkdownPage Format( Scene page, ShapeKindRegistry kinds, ShapeContext context,
        ImmutableArray<ShapeId> selection = default, bool includeHeading = true, string? hiddenText = null )
    {
        var covered = RedactionStack
            .Of( page.Shapes )
            .Covered( page.Shapes, kinds, context );

        var texts = ReadTexts( page, kinds, context, selection, covered, hiddenText );
        if ( texts.IsEmpty )
        {
            return new( "", 0 );
        }

        var numbers = ReadCalloutNumbers( page, covered );
        var numbered = CalloutList( texts, numbers );
        var blocks = new List<string>( );
        if ( includeHeading && selection.IsDefaultOrEmpty && !string.IsNullOrWhiteSpace( page.Name ) )
        {
            blocks.Add( HeadingPrefix + MarkdownHeading.Escape( page.Name ) );
        }

        var listWritten = false;
        foreach ( var text in texts )
        {
            if ( numbers.ContainsKey( text.Id ) )
            {
                if ( !listWritten )
                {
                    blocks.Add( numbered );
                    listWritten = true;
                }
            }
            else
            {
                blocks.Add( FormatText( text.Text, StickyNotes.IsNote( text ) ? NotePrefix : "" ) );
            }
        }

        var markdown = string.Join( ParagraphBreak, blocks );
        if ( !markdown.EndsWith( LineBreak, StringComparison.Ordinal ) )
        {
            markdown += LineBreak;
        }

        return new( markdown, texts.Length );
    }

    private static ImmutableArray<TextShape> ReadTexts( Scene page, ShapeKindRegistry kinds, ShapeContext context, ImmutableArray<ShapeId> selection,
        HashSet<ShapeId> covered, string? hiddenText )
    {
        var selected = selection.IsDefaultOrEmpty ? null : selection.ToHashSet( );
        var texts = page.Shapes
            .OfType<TextShape>( )
            .Where( text => !string.IsNullOrWhiteSpace( text.Text ) && (selected is null || selected.Contains( text.Id )) )
            .Where( text => hiddenText is not null || !covered.Contains( text.Id ) );

        var ordered = PageReadingOrder.Order( texts, text => kinds.WorldBounds( text, context ) );

        return [.. ordered.Select( text => covered.Contains( text.Id ) ? text with { Text = hiddenText! } : text )];
    }

    private static Dictionary<ShapeId, int> ReadCalloutNumbers( Scene page, HashSet<ShapeId> covered )
    {
        var shapes = page.Shapes
            .Where( shape => shape is not CalloutShape || !covered.Contains( shape.Id ) )
            .ToDictionary( shape => shape.Id );

        var numbers = new Dictionary<ShapeId, int>( );
        foreach ( var arrow in page.Shapes.OfType<ArrowShape>( ) )
        {
            if ( arrow.StartAttachment is not { } start || arrow.EndAttachment is not { } end )
            {
                continue;
            }

            AddPair( shapes.GetValueOrDefault( start ), shapes.GetValueOrDefault( end ), numbers );
            AddPair( shapes.GetValueOrDefault( end ), shapes.GetValueOrDefault( start ), numbers );
        }

        return numbers;
    }

    private static void AddPair( Shape? first, Shape? second, Dictionary<ShapeId, int> numbers )
    {
        if ( first is not CalloutShape callout || second is not TextShape text )
        {
            return;
        }

        // Multiple explicit connectors still produce one text item; the lowest attached number wins deterministically.
        if ( !numbers.TryGetValue( text.Id, out var current ) || callout.Number < current )
        {
            numbers[text.Id] = callout.Number;
        }
    }

    private static string CalloutList( ImmutableArray<TextShape> texts, Dictionary<ShapeId, int> numbers )
    {
        var ordered = texts
            .Where( text => numbers.ContainsKey( text.Id ) )
            .OrderBy( text => numbers[text.Id] )
            .ToImmutableArray( );

        var consecutive = HasConsecutiveNumbers( ordered, numbers );
        var items = ordered.Select( text => FormatCallout( text.Text, numbers[text.Id], consecutive ) );

        return string.Join( LineBreak, items );
    }

    private static bool HasConsecutiveNumbers( ImmutableArray<TextShape> ordered, Dictionary<ShapeId, int> numbers )
    {
        if ( ordered.Any( text => numbers[text.Id] > MaximumOrderedNumber ) )
        {
            return false;
        }

        for ( var index = 1; index < ordered.Length; index++ )
        {
            if ( numbers[ordered[index].Id] != numbers[ordered[index - 1].Id] + 1 )
            {
                return false;
            }
        }

        return true;
    }

    private static string NumberPrefix( int number, bool consecutive )
    {
        var label = number.ToString( CultureInfo.InvariantCulture );
        if ( consecutive )
        {
            return label + NumberSuffix;
        }

        return BoldNumberPrefix + label + BoldNumberSuffix;
    }

    private static string FormatCallout( string text, int number, bool consecutive )
    {
        var prefix = NumberPrefix( number, consecutive );
        if ( !consecutive )
        {
            // A separate label paragraph lets an authored list, heading or code block begin its own block.
            prefix = prefix.TrimEnd( ) + ParagraphBreak + new string( ' ', NotePrefix.Length );
        }

        return FormatText( text, prefix );
    }

    private static string FormatText( string text, string prefix )
    {
        var list = MarkdownTextLists.Format( text, prefix );
        if ( list is not null )
        {
            return list;
        }

        var lines = text.Split( LineBreak );
        var literal = MarkdownCode.LiteralLines( lines );
        var last = LastContentLine( lines, literal );
        var indent = ContinuationIndent( prefix );
        var formatted = new StringBuilder( prefix );
        for ( var index = 0; index <= last; index++ )
        {
            if ( index > 0 )
            {
                formatted
                    .Append( LineBreak )
                    .Append( indent );
            }

            if ( !literal[index] && string.IsNullOrWhiteSpace( lines[index] ) )
            {
                continue;
            }

            formatted.Append( lines[index] );
            if ( index < last && !literal[index] )
            {
                formatted.Append( HardBreakSpaces );
            }
        }

        return formatted.ToString( );
    }

    private static int LastContentLine( string[] lines, bool[] literal )
    {
        var last = lines.Length - 1;
        while ( last >= 0 && !literal[last] && string.IsNullOrWhiteSpace( lines[last] ) )
        {
            last--;
        }

        return last;
    }

    private static string ContinuationIndent( string prefix )
    {
        var width = prefix.Length;
        if ( prefix.StartsWith( NotePrefix, StringComparison.Ordinal ) )
        {
            width = NotePrefix.Length;
        }

        return new string( ' ', width );
    }
}
