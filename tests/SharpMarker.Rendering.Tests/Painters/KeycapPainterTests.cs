using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// A row's keys that do not all fit keep the first, the command's main key, and give way to an ellipsis after it, as Help's single key
/// pill once ended in one.
/// </summary>
public sealed class KeycapPainterTests
{
    private const int Scale = 2;

    private const int BitmapWidth = 160;

    private const int BitmapHeight = 40;

    /// <summary>Where the keys' room ends, in points.</summary>
    private const float RoomRight = 140;

    private const float RoomTop = 10;

    /// <summary>The keys' room in a 240 px Help row, which gives its keys 45% of the row.</summary>
    private const float HelpRoom = 108;

    /// <summary>A room narrower than one long key.</summary>
    private const float NarrowRoom = 40;

    /// <summary>How far below a keycap's top its fill is clear of the letters, in points.</summary>
    private const float FillProbe = 3;

    private const string KeySeparator = " / ";

    private const string Ellipsis = "…";

    [Fact]
    public void KeysThatDoNotFitKeepTheFirstOnesAndEndInAnEllipsis( )
    {
        string[] keys = ["Ctrl+F1", "2", "3", "4", "5", "6", "7", "8"];
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var context = new ChromeContext( text );

        using var drawn = Draw( context, string.Join( KeySeparator, keys ), HelpRoom );
        var shown = KeycapCount( drawn, context ) - 1;
        using var expected = Draw( context, string.Join( KeySeparator, keys.Take( shown ).Append( Ellipsis ) ), HelpRoom );

        Assert.InRange( shown, 1, keys.Length - 1 );
        Assert.True( expected.Bytes.SequenceEqual( drawn.Bytes ), $"The {shown} keys shown are not the first ones followed by an ellipsis." );
    }

    [Fact]
    public void AFirstKeyTooLongForTheRoomIsShortenedRatherThanLeftOut( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var context = new ChromeContext( text );

        using var drawn = Draw( context, "Ctrl+Shift+Alt+F12 / X", NarrowRoom );
        using var expected = Draw( context, "Ctrl+Shift+Alt+F12", NarrowRoom );

        Assert.True( expected.Bytes.SequenceEqual( drawn.Bytes ), "The first key gave way to a later one." );
    }

    [Fact]
    public void KeysThatFitAreAllShownWithoutAnEllipsis( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var context = new ChromeContext( text );

        using var drawn = Draw( context, "F / Left + drag", HelpRoom );

        Assert.Equal( 2, KeycapCount( drawn, context ) );
    }

    private static SKBitmap Draw( ChromeContext context, string shortcut, float width )
    {
        var bitmap = new SKBitmap( BitmapWidth * Scale, BitmapHeight * Scale, SKColorType.Rgba8888, SKAlphaType.Premul );
        using var canvas = new SKCanvas( bitmap );
        using var paint = new SKPaint { IsAntialias = true };
        canvas.Clear( context.Panel );
        canvas.Scale( Scale );

        var room = new SKRect( RoomRight - width, RoomTop, RoomRight, RoomTop + KeycapPainter.Height );
        KeycapPainter.Draw( canvas, paint, context, shortcut, room, enabled: true );

        return bitmap;
    }

    /// <summary>The runs of keycap fill along a line just below the keycaps' tops, above their letters.</summary>
    private static int KeycapCount( SKBitmap bitmap, ChromeContext context )
    {
        var y = ( int ) ((RoomTop + FillProbe) * Scale);
        var count = 0;
        var inside = false;
        for ( var x = 0; x < bitmap.Width; x++ )
        {
            var keycap = bitmap.GetPixel( x, y ) != context.Panel;
            if ( keycap && !inside )
            {
                count++;
            }

            inside = keycap;
        }

        return count;
    }
}
