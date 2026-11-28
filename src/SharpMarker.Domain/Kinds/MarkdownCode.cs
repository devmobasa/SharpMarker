namespace SharpMarker.Domain.Kinds;

internal enum MarkdownCodeLine
{
    None, Indented, FenceStart, Fenced, SpanStart, SpanContinuation, SpanEnd
}

/// <summary>Locates literal code lines so prose hard breaks do not change their contents.</summary>
internal static class MarkdownCode
{
    private const int MinimumFenceLength = 3;

    private const int CodeIndentSpaces = 4;

    private const int MaximumOrderedDigits = 9;

    internal static bool[] LiteralLines( string[] lines )
    {
        // Keep the existing indentation rules for text that needs no Unicode marker conversion.
        var code = ReadLines( lines, trackAncestors: false );

        return code
            .Select( IsLiteral )
            .ToArray( );
    }

    internal static bool IsLiteral( MarkdownCodeLine line ) => line is not (MarkdownCodeLine.None or MarkdownCodeLine.SpanEnd);

    internal static bool ProtectsPrefix( MarkdownCodeLine line ) =>
        line is MarkdownCodeLine.Indented or MarkdownCodeLine.Fenced or MarkdownCodeLine.SpanContinuation or MarkdownCodeLine.SpanEnd;

    internal static MarkdownCodeLine[] ReadLines( string[] lines, bool trackAncestors = true )
    {
        var literal = new MarkdownCodeLine[lines.Length];
        var containers = new ListContainers( );
        var fenceCharacter = '\0';
        var fenceLength = 0;
        var fenceListIndent = 0;
        var indented = false;
        var paragraph = false;
        for ( var index = 0; index < lines.Length; index++ )
        {
            var line = lines[index];
            var content = WithoutQuotes( line );
            var trimmed = content.TrimStart( ' ' );
            var indent = content.Length - trimmed.Length;
            if ( fenceLength > 0 )
            {
                literal[index] = MarkdownCodeLine.Fenced;
                if ( IsClosingFence( trimmed, indent - fenceListIndent, fenceCharacter, fenceLength ) )
                {
                    fenceLength = 0;
                }

                continue;
            }

            var parentIndent = trackAncestors ? containers.ParentIndent( indent, string.IsNullOrWhiteSpace( line ) ) : 0;
            var relativeIndent = indent - parentIndent;
            var listMarker = ListMarkerLength( trimmed );
            if ( relativeIndent >= CodeIndentSpaces )
            {
                listMarker = 0;
            }

            if ( IsIndentedCode( content, relativeIndent, indented, paragraph ) )
            {
                literal[index] = MarkdownCodeLine.Indented;
                indented = true;
                paragraph = false;

                continue;
            }

            indented = false;
            if ( listMarker > 0 )
            {
                containers.Enter( indent + listMarker );
            }

            var fence = trimmed[listMarker..];
            var run = FenceLength( fence );
            if ( IsOpeningFence( fence, relativeIndent, run ) )
            {
                fenceCharacter = fence[0];
                fenceLength = run;
                fenceListIndent = listMarker == 0 ? parentIndent : indent + listMarker;
                literal[index] = MarkdownCodeLine.FenceStart;
                paragraph = false;

                continue;
            }

            paragraph = !string.IsNullOrWhiteSpace( line );
        }

        PreserveCodeSpans( lines, literal );

        return literal;
    }

    private static string WithoutQuotes( string line )
    {
        var content = line;
        while ( content.TrimStart( ' ' ).StartsWith( '>' ) )
        {
            content = content.TrimStart( ' ' )[1..];
            if ( content.StartsWith( ' ' ) )
            {
                content = content[1..];
            }
        }

        return content;
    }

    internal static int ListMarkerLength( ReadOnlySpan<char> content )
    {
        if ( content.Length < 2 )
        {
            return 0;
        }

        if ( content[0] is '-' or '*' or '+' && content[1] == ' ' )
        {
            return 2;
        }

        var digits = 0;
        while ( digits < content.Length && char.IsAsciiDigit( content[digits] ) )
        {
            digits++;
        }

        if ( digits is > 0 and <= MaximumOrderedDigits && digits + 1 < content.Length &&
             content[digits] is '.' or ')' && content[digits + 1] == ' ' )
        {
            return digits + 2;
        }

        return 0;
    }

    private static void PreserveCodeSpans( string[] lines, MarkdownCodeLine[] literal )
    {
        for ( var line = 0; line < lines.Length; line++ )
        {
            if ( literal[line] != MarkdownCodeLine.None )
            {
                continue;
            }

            for ( var column = 0; column < lines[line].Length; column++ )
            {
                if ( lines[line][column] != '`' || IsEscaped( lines[line], column ) )
                {
                    continue;
                }

                var length = BackticksAt( lines[line], column );
                var end = CodeSpanEnd( lines, literal, line, column + length, length );
                if ( end is { } closing )
                {
                    if ( closing.Line > line )
                    {
                        if ( literal[line] == MarkdownCodeLine.SpanEnd )
                        {
                            literal[line] = MarkdownCodeLine.SpanContinuation;
                        }
                        else
                        {
                            literal[line] = MarkdownCodeLine.SpanStart;
                        }

                        for ( var covered = line + 1; covered < closing.Line; covered++ )
                        {
                            literal[covered] = MarkdownCodeLine.SpanContinuation;
                        }

                        literal[closing.Line] = MarkdownCodeLine.SpanEnd;
                    }

                    line = closing.Line;
                    column = closing.Column + length - 1;
                }
                else
                {
                    column += length - 1;
                }
            }
        }
    }

    private static (int Line, int Column)? CodeSpanEnd( string[] lines, MarkdownCodeLine[] literal, int startLine, int startColumn, int length )
    {
        for ( var line = startLine; line < lines.Length && !IsFence( literal[line] ) && !string.IsNullOrWhiteSpace( lines[line] ); line++ )
        {
            var first = line == startLine ? startColumn : 0;
            for ( var column = first; column < lines[line].Length; column++ )
            {
                var run = BackticksAt( lines[line], column );
                if ( run == length )
                {
                    return (line, column);
                }

                column += Math.Max( 0, run - 1 );
            }
        }

        return null;
    }

    private static bool IsFence( MarkdownCodeLine line ) => line is MarkdownCodeLine.FenceStart or MarkdownCodeLine.Fenced;

    /// <summary>Content indents of open list ancestors; blanks retain them and dedenting retires only the deeper containers.</summary>
    private sealed class ListContainers
    {
        private readonly Stack<int> _contentIndents = new( );

        internal int ParentIndent( int indent, bool blank )
        {
            if ( blank )
            {
                return _contentIndents.Count > 0 ? _contentIndents.Peek( ) : 0;
            }

            while ( _contentIndents.TryPeek( out var content ) && indent < content )
            {
                _contentIndents.Pop( );
            }

            return _contentIndents.Count > 0 ? _contentIndents.Peek( ) : 0;
        }

        internal void Enter( int contentIndent ) => _contentIndents.Push( contentIndent );
    }

    private static int BackticksAt( string line, int column )
    {
        var end = column;
        while ( end < line.Length && line[end] == '`' )
        {
            end++;
        }

        return end - column;
    }

    private static bool IsEscaped( string line, int column )
    {
        var slashes = 0;
        for ( var index = column - 1; index >= 0 && line[index] == '\\'; index-- )
        {
            slashes++;
        }

        return slashes % 2 != 0;
    }

    private static bool IsIndentedCode( string line, int indent, bool indented, bool paragraph ) =>
        indented && string.IsNullOrWhiteSpace( line ) || !paragraph && (indent >= CodeIndentSpaces || line.StartsWith( '\t' ));

    private static bool IsOpeningFence( string content, int indent, int run ) =>
        indent < CodeIndentSpaces && run >= MinimumFenceLength && (content[0] != '`' || !content.AsSpan( run ).Contains( '`' ));

    private static bool IsClosingFence( string content, int indent, char character, int length ) =>
        indent < CodeIndentSpaces && content.StartsWith( character ) && FenceLength( content ) >= length &&
        content.AsSpan( FenceLength( content ) ).Trim( ).IsEmpty;

    private static int FenceLength( string content )
    {
        if ( content.Length == 0 || content[0] is not ('`' or '~') )
        {
            return 0;
        }

        var length = 1;
        while ( length < content.Length && content[length] == content[0] )
        {
            length++;
        }

        return length;
    }
}
