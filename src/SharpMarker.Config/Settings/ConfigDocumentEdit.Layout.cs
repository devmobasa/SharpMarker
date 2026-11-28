using System.Text;
using System.Text.Json;

namespace SharpMarker.Config;

internal sealed partial class ConfigDocumentEdit
{
    private static string DetectNewline( byte[] source ) => source.AsSpan( ).IndexOf( "\r\n"u8 ) >= 0 ? "\r\n" : "\n";

    private static string DetectIndent( byte[] source )
    {
        var shortest = "";
        var text = Encoding.UTF8.GetString( source );
        foreach ( var line in text.Split( '\n' ) )
        {
            var prefix = IndentPrefix( line );
            if ( prefix.Length > 0 && line.AsSpan( prefix.Length ).StartsWith( "\"", StringComparison.Ordinal ) &&
                 (shortest.Length == 0 || prefix.Length < shortest.Length) )
            {
                shortest = prefix;
            }
        }

        return shortest.Length == 0 ? LocalNames.DefaultIndent : shortest;
    }

    private static string IndentPrefix( string line )
    {
        var length = 0;
        while ( length < line.Length && line[length] is ' ' or '\t' )
        {
            length++;
        }

        return line[..length];
    }

    private string MemberIndent( ConfigSyntax.Value node, string indent )
    {
        foreach ( var entry in node.Entries )
        {
            var start = LineStart( entry.Start );
            if ( IsWhitespace( start, entry.Start ) && start < entry.Start )
            {
                return Encoding.UTF8.GetString( _source, start, entry.Start - start );
            }
        }

        return indent + _indent;
    }

    private int LineStart( int position ) => _lineStarts[position];

    private bool IsWhitespace( int start, int end ) => _source.AsSpan( start, end - start ).IndexOfAnyExcept( ( byte ) ' ', ( byte ) '\t' ) < 0;

    private string Render( JsonElement value, string indent )
    {
        using var stream = new MemoryStream( );
        var options = new JsonWriterOptions { Indented = true, IndentCharacter = _indent[0], IndentSize = _indent.Length, NewLine = _newline };
        using ( var writer = new Utf8JsonWriter( stream, options ) )
        {
            value.WriteTo( writer );
        }

        var text = Encoding.UTF8.GetString( stream.ToArray( ) );

        return text.Replace( _newline, _newline + indent, StringComparison.Ordinal );
    }

    private static string Quote( string value )
    {
        using var stream = new MemoryStream( );
        using ( var writer = new Utf8JsonWriter( stream ) )
        {
            writer.WriteStringValue( value );
        }

        return Encoding.UTF8.GetString( stream.ToArray( ) );
    }

    private string CommentsWithin( int first, int end )
    {
        var result = new StringBuilder( );
        for ( var index = first; index < end; index++ )
        {
            var comment = _syntax.Comments[index];
            result.Append( Encoding.UTF8.GetString( _source, comment.Start, comment.End - comment.Start ) );
            result.Append( comment.IsLine ? _newline : " " );
        }

        return result.ToString( );
    }

    private void RemoveEntry( ConfigSyntax.Entry entry, List<Edit> edits, bool commentsMoved = false )
    {
        var endComment = commentsMoved ? entry.Value.FirstComment : entry.Value.EndComment;
        var comments = CommentsWithin( entry.FirstComment, endComment );
        edits.Add( new( entry.Start, entry.Value.End, Encoding.UTF8.GetBytes( comments ) ) );
    }

    private void FinishContainer( ConfigSyntax.Value node, string indent, string memberIndent, List<string> additions,
        List<Edit> edits, HashSet<ConfigSyntax.Entry> removed )
    {
        var kept = node.Entries
            .Where( entry => !removed.Contains( entry ) )
            .ToList( );
        var trailingComma = node.Entries.LastOrDefault( )?.Comma >= 0;
        foreach ( var entry in node.Entries )
        {
            var needsComma = !removed.Contains( entry ) && (entry != kept[^1] || additions.Count > 0 || trailingComma);
            if ( entry.Comma >= 0 && !needsComma )
            {
                edits.Add( new( entry.Comma, entry.Comma + 1, [] ) );
            }
            else if ( entry.Comma < 0 && needsComma )
            {
                edits.Add( new( entry.Value.End, entry.Value.End, ","u8.ToArray( ) ) );
            }
        }

        if ( additions.Count == 0 )
        {
            return;
        }

        var closing = node.End - 1;
        var lineStart = LineStart( closing );
        var multiline = IsWhitespace( lineStart, closing );
        var position = multiline ? lineStart : closing;
        var content = string.Join( "," + _newline + memberIndent, additions );
        var suffix = trailingComma ? "," : "";
        var text = memberIndent + content + suffix + _newline;
        if ( !multiline )
        {
            text = _newline + text + indent;
        }

        edits.Add( new( position, position, Encoding.UTF8.GetBytes( text ) ) );
    }

    private byte[] Apply( int start, int end, List<Edit> edits )
    {
        using var stream = new MemoryStream( );
        var offset = start;
        var ordered = edits
            .OrderBy( edit => edit.Start )
            .ThenBy( edit => edit.End );
        foreach ( var edit in ordered )
        {
            if ( edit.Start < offset || edit.End > end )
            {
                throw new InvalidOperationException( "Configuration edits overlap." );
            }

            stream.Write( _source.AsSpan( offset, edit.Start - offset ) );
            stream.Write( edit.Bytes );
            offset = edit.End;
        }

        stream.Write( _source.AsSpan( offset, end - offset ) );

        return stream.ToArray( );
    }
}

file static class LocalNames
{
    internal const string DefaultIndent = "  ";
}
