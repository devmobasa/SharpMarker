using System.Text;

namespace SharpMarker.Platform.Wayland;

internal sealed record SurroundingTextWindow( string Text, int CaretBytes, int AnchorBytes )
{
    internal static SurroundingTextWindow Create( string text, int caret, int anchor )
    {
        caret = Math.Clamp( caret < 0 ? text.Length : caret, 0, text.Length );
        anchor = Math.Clamp( anchor < 0 ? caret : anchor, 0, text.Length );
        var stops = new List<(int Characters, int Bytes)> { (0, 0) };
        var characters = 0;
        var bytes = 0;
        foreach ( var rune in text.EnumerateRunes( ) )
        {
            characters += rune.Utf16SequenceLength;
            bytes += rune.Utf8SequenceLength;
            stops.Add( (characters, bytes) );
        }

        var caretByte = stops.Last( stop => stop.Characters <= caret ).Bytes;

        var anchorByte = stops.Last( stop => stop.Characters <= anchor ).Bytes;

        var centre = (caretByte + anchorByte) / 2;
        var leftByte = Math.Clamp( centre - 2000, 0, Math.Max( 0, bytes - 4000 ) );
        var left = stops.First( stop => stop.Bytes >= leftByte );
        var right = stops.Last( stop => stop.Bytes <= left.Bytes + 4000 );

        return new( text[left.Characters..right.Characters], Math.Clamp( caretByte - left.Bytes, 0, right.Bytes - left.Bytes ),
            Math.Clamp( anchorByte - left.Bytes, 0, right.Bytes - left.Bytes ) );
    }

    internal static int DeleteBefore( string text, int offset, uint count )
    {
        var bytes = ( long ) count;
        var characters = 0;
        foreach ( var rune in text[..offset]
                     .EnumerateRunes( )
                     .Reverse( ) )
        {
            if ( bytes <= 0 )
            {
                break;
            }

            characters += rune.Utf16SequenceLength;
            bytes -= rune.Utf8SequenceLength;
        }

        return characters;
    }

    internal static int DeleteAfter( string text, int offset, uint count )
    {
        var bytes = ( long ) count;
        var characters = 0;
        foreach ( var rune in text[offset..]
                     .EnumerateRunes( ) )
        {
            if ( bytes <= 0 )
            {
                break;
            }

            characters += rune.Utf16SequenceLength;
            bytes -= rune.Utf8SequenceLength;
        }

        return characters;
    }
}
