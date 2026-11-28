using System.Text.Json;

namespace SharpMarker.Config;

/// <summary>Token spans leave trivia owned by the original bytes, including comments between a value and its comma.</summary>
internal sealed class ConfigSyntax( byte[] source )
{
    internal sealed record Entry( string? Name, int Start, int NameEnd, Value Value, int Comma, int FirstComment );

    internal sealed record Value( JsonTokenType Kind, int Start, int End, List<Entry> Entries, int FirstComment, int EndComment );

    internal sealed record Comment( int Start, int End, bool IsLine );

    internal List<Comment> Comments { get; } = [];

    internal Value Parse( )
    {
        var reader = new Utf8JsonReader( source, new JsonReaderOptions { CommentHandling = JsonCommentHandling.Allow, AllowTrailingCommas = true } );
        ReadToken( ref reader );
        var root = ReadValue( ref reader );
        while ( reader.Read( ) )
        {
            RecordComment( ref reader );
        }

        return root;
    }

    private void ReadToken( ref Utf8JsonReader reader )
    {
        while ( reader.Read( ) )
        {
            if ( reader.TokenType != JsonTokenType.Comment )
            {
                return;
            }

            RecordComment( ref reader );
        }
    }

    private void RecordComment( ref Utf8JsonReader reader )
    {
        if ( reader.TokenType == JsonTokenType.Comment )
        {
            var start = checked(( int ) reader.TokenStartIndex);
            Comments.Add( new( start, checked(( int ) reader.BytesConsumed), source[start + 1] == '/' ) );
        }
    }

    private Value ReadValue( ref Utf8JsonReader reader )
    {
        var start = checked(( int ) reader.TokenStartIndex);
        var kind = reader.TokenType;
        var firstComment = Comments.Count;
        if ( kind is not (JsonTokenType.StartObject or JsonTokenType.StartArray) )
        {
            return new( kind, start, checked(( int ) reader.BytesConsumed), [], firstComment, firstComment );
        }

        var entries = ReadEntries( ref reader, kind );
        var end = checked(( int ) reader.BytesConsumed);

        return new( kind, start, end, entries, firstComment, Comments.Count );
    }

    private List<Entry> ReadEntries( ref Utf8JsonReader reader, JsonTokenType kind )
    {
        var entries = new List<Entry>( );
        ReadToken( ref reader );
        while ( reader.TokenType is not (JsonTokenType.EndObject or JsonTokenType.EndArray) )
        {
            var start = checked(( int ) reader.TokenStartIndex);
            var nameEnd = start;
            var entryFirstComment = Comments.Count;
            string? name = null;
            if ( kind == JsonTokenType.StartObject )
            {
                name = reader.GetString( );
                nameEnd = start + reader.ValueSpan.Length + 2;
                ReadToken( ref reader );
            }

            var value = ReadValue( ref reader );
            var firstComment = Comments.Count;
            ReadToken( ref reader );
            var boundary = checked(( int ) reader.TokenStartIndex);
            var comma = FindComma( value.End, boundary, firstComment );
            entries.Add( new( name, start, nameEnd, value, comma, entryFirstComment ) );
        }

        return entries;
    }

    private int FindComma( int start, int end, int firstComment )
    {
        // Only the comments read between this value and the next token can contain separator trivia.
        for ( var index = firstComment; index < Comments.Count; index++ )
        {
            var comment = Comments[index];
            for ( ; start < comment.Start; start++ )
            {
                if ( source[start] == ',' )
                {
                    return start;
                }
            }

            start = comment.End;
        }

        for ( ; start < end; start++ )
        {
            if ( source[start] == ',' )
            {
                return start;
            }
        }

        return -1;
    }
}
