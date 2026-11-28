using System.Text;

namespace SharpMarker.Domain.Kinds;

/// <summary>Converts plain Unicode list characters outside code, retaining authored indentation.</summary>
internal static class MarkdownTextLists
{
    private const string NotePrefix = "- ";

    private const string UntickedTask = "- [ ] ";

    private const string TickedTask = "- [x] ";

    private const string HardBreak = "  ";

    internal static string? Format( string text, string prefix )
    {
        var original = text.Split( '\n' );
        var lines = ConvertLines( original );
        var code = MarkdownCode.ReadLines( lines );
        var literal = code
            .Select( MarkdownCode.IsLiteral )
            .ToArray( );

        var hasConversion = false;
        var allLists = true;
        for ( var index = 0; index < lines.Length; index++ )
        {
            if ( MarkdownCode.ProtectsPrefix( code[index] ) )
            {
                lines[index] = original[index];
            }

            hasConversion |= lines[index] != original[index];
            if ( !string.IsNullOrWhiteSpace( lines[index] ) && !IsList( lines[index], literal[index] ) )
            {
                allLists = false;
            }
        }

        if ( !hasConversion )
        {
            return null;
        }

        if ( prefix == NotePrefix && allLists )
        {
            prefix = "";
        }

        return JoinLines( lines, literal, prefix );
    }

    private static string[] ConvertLines( string[] original )
    {
        var code = MarkdownCode.ReadLines( original );
        var lines = new string[original.Length];
        for ( var index = 0; index < original.Length; index++ )
        {
            lines[index] = original[index];
            if ( code[index] is not (MarkdownCodeLine.Fenced or MarkdownCodeLine.SpanContinuation or MarkdownCodeLine.SpanEnd) )
            {
                lines[index] = ConvertLine( original[index] );
            }
        }

        return lines;
    }

    private static string JoinLines( string[] lines, bool[] literal, string prefix )
    {
        var last = lines.Length - 1;
        while ( last >= 0 && !literal[last] && string.IsNullOrWhiteSpace( lines[last] ) )
        {
            last--;
        }

        var width = prefix.StartsWith( NotePrefix, StringComparison.Ordinal ) ? NotePrefix.Length : prefix.Length;
        var indent = new string( ' ', width );
        var output = new StringBuilder( prefix );
        for ( var index = 0; index <= last; index++ )
        {
            if ( index > 0 )
            {
                output.Append( '\n' );
                if ( NeedsBlockBreak( lines, literal, index ) )
                {
                    output.Append( '\n' );
                }

                output.Append( indent );
            }

            output.Append( lines[index] );
            if ( NeedsHardBreak( lines, literal, index, last ) )
            {
                output.Append( HardBreak );
            }
        }

        return output.ToString( );
    }

    private static bool NeedsBlockBreak( string[] lines, bool[] literal, int index )
    {
        var current = lines[index];
        var previous = lines[index - 1];
        if ( literal[index] || literal[index - 1] || string.IsNullOrWhiteSpace( current ) || string.IsNullOrWhiteSpace( previous ) )
        {
            return false;
        }

        if ( IsList( current, false ) != IsList( previous, false ) )
        {
            return true;
        }

        var spaces = TextListMarkers.LeadingSpaces( current );
        var oldSpaces = TextListMarkers.LeadingSpaces( previous );

        return IsList( current, false ) && spaces == oldSpaces && char.IsAsciiDigit( current[spaces] ) != char.IsAsciiDigit( previous[oldSpaces] );
    }

    private static bool NeedsHardBreak( string[] lines, bool[] literal, int index, int last ) =>
        index < last && !literal[index] && !literal[index + 1] &&
        !string.IsNullOrWhiteSpace( lines[index] ) && !string.IsNullOrWhiteSpace( lines[index + 1] ) &&
        !IsList( lines[index], false ) && !IsList( lines[index + 1], false );

    private static bool IsList( string line, bool literal )
    {
        var body = line.AsSpan( TextListMarkers.LeadingSpaces( line ) );

        return !literal && MarkdownCode.ListMarkerLength( body ) > 0;
    }

    private static string ConvertLine( string line )
    {
        var spaces = TextListMarkers.LeadingSpaces( line );
        var body = line[spaces..];
        var marker = body switch
        {
            _ when body.StartsWith( TextListMarkers.Bullet, StringComparison.Ordinal ) => NotePrefix,
            _ when body.StartsWith( TextListMarkers.Unchecked, StringComparison.Ordinal ) => UntickedTask,
            _ when body.StartsWith( TextListMarkers.Checked, StringComparison.Ordinal ) => TickedTask,
            _ => null
        };

        return marker is null ? line : line[..spaces] + marker + body[TextListMarkers.Bullet.Length..];
    }
}
