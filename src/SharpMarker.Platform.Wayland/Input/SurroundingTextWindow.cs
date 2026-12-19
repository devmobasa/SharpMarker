using System.Text;

namespace SharpMarker.Platform.Wayland;

internal readonly record struct SurroundingTextWindow( string Text, int CaretBytes, int AnchorBytes )
{
    private const int MaximumWindowBytes = 4000;

    private const int HalfWindowBytes = MaximumWindowBytes / 2;

    internal static SurroundingTextWindow Create( string text, int caret, int anchor )
    {
        caret = Math.Clamp( caret < 0 ? text.Length : caret, 0, text.Length );
        anchor = Math.Clamp( anchor < 0 ? caret : anchor, 0, text.Length );

        var characters = 0;
        var bytes = 0;
        var caretByte = 0;
        var anchorByte = 0;
        foreach ( var rune in text.EnumerateRunes( ) )
        {
            characters += rune.Utf16SequenceLength;
            bytes += rune.Utf8SequenceLength;
            if ( characters <= caret )
            {
                caretByte = bytes;
            }

            if ( characters <= anchor )
            {
                anchorByte = bytes;
            }
        }

        if ( bytes <= MaximumWindowBytes )
        {
            return new( text, caretByte, anchorByte );
        }

        var centre = (caretByte + anchorByte) / 2;
        var leftTarget = Math.Clamp( centre - HalfWindowBytes, 0, Math.Max( 0, bytes - MaximumWindowBytes ) );
        var (leftChars, leftBytes, rightChars, rightBytes) = SliceBounds( text, leftTarget );

        return new( text[leftChars..rightChars], Math.Clamp( caretByte - leftBytes, 0, rightBytes - leftBytes ),
            Math.Clamp( anchorByte - leftBytes, 0, rightBytes - leftBytes ) );
    }

    private static (int LeftChars, int LeftBytes, int RightChars, int RightBytes) SliceBounds( string text, int leftTarget )
    {
        var leftFound = leftTarget == 0;
        var leftChars = 0;
        var leftBytes = 0;
        var rightChars = 0;
        var rightBytes = 0;
        var characters = 0;
        var bytes = 0;
        foreach ( var rune in text.EnumerateRunes( ) )
        {
            characters += rune.Utf16SequenceLength;
            bytes += rune.Utf8SequenceLength;
            if ( !leftFound && bytes >= leftTarget )
            {
                leftFound = true;
                leftChars = characters;
                leftBytes = bytes;
                rightChars = characters;
                rightBytes = bytes;
            }

            if ( leftFound && bytes <= leftBytes + MaximumWindowBytes )
            {
                rightChars = characters;
                rightBytes = bytes;
            }
        }

        return (leftChars, leftBytes, rightChars, rightBytes);
    }

    internal static int DeleteBefore( string text, int offset, uint count )
    {
        if ( count == 0 || offset <= 0 )
        {
            return 0;
        }

        var remaining = ( long ) count;
        var characters = 0;
        var span = text.AsSpan( 0, offset );
        while ( remaining > 0 && !span.IsEmpty )
        {
            var status = Rune.DecodeLastFromUtf16( span, out var rune, out var consumed );
            if ( status != System.Buffers.OperationStatus.Done )
            {
                consumed = 1;
                rune = Rune.ReplacementChar;
            }

            characters += consumed;
            remaining -= rune.Utf8SequenceLength;
            span = span[..^consumed];
        }

        return characters;
    }

    internal static int DeleteAfter( string text, int offset, uint count )
    {
        if ( count == 0 || offset >= text.Length )
        {
            return 0;
        }

        var remaining = ( long ) count;
        var characters = 0;
        foreach ( var rune in text.AsSpan( offset ).EnumerateRunes( ) )
        {
            if ( remaining <= 0 )
            {
                break;
            }

            characters += rune.Utf16SequenceLength;
            remaining -= rune.Utf8SequenceLength;
        }

        return characters;
    }
}
