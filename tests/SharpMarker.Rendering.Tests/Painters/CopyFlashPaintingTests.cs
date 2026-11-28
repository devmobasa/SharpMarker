using System.Collections.Immutable;
using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>The copy flash: an accent outline inside a fainter glow, faded as one by its opacity, with nothing painted inside it.</summary>
public sealed class CopyFlashPaintingTests
{
    private static readonly SKColor Board = new( 250, 250, 250 );

    private static readonly SKColor Accent = new( 32, 114, 213 );

    [Fact]
    public void TheOutlineShowsTheAccentInsideAFainterGlowAndLeavesTheInsideAlone( )
    {
        using var target = Render( 1 );

        Assert.Equal( Accent, target.GetPixel( 200, 80 ) );
        Assert.Equal( Accent, target.GetPixel( 100, 150 ) );
        var glow = target.GetPixel( 200, 77 );
        Assert.NotEqual( Board, glow );
        Assert.True( glow.Blue > glow.Red );
        Assert.Equal( Board, target.GetPixel( 200, 150 ) );
        Assert.Equal( Board, target.GetPixel( 200, 70 ) );
    }

    [Fact]
    public void AFadingOutlineLetsTheBoardShowThrough( )
    {
        using var fading = Render( 0.5f );

        var core = fading.GetPixel( 200, 80 );
        Assert.InRange( core.Red, Accent.Red + 60, Board.Red - 40 );
        Assert.Equal( Board, fading.GetPixel( 200, 150 ) );
    }

    private static SKBitmap Render( float opacity )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        var target = ComposerTests.Target( );
        composer.Render( target, Frame( new( 100, 80, 300, 220 ), opacity ), new( new( 400, 300 ) ) );

        return target;
    }

    internal static ImmutableArray<DisplayNode> Frame( Rect2 box, float opacity )
    {
        var outline = new SelectionFrameVisual( new( box.Left, box.Top ), new( box.Right, box.Top ), new( box.Right, box.Bottom ), new( box.Left, box.Bottom ),
            null );

        return ComposerTests
            .Frame( [] )
            .Add( new( new( NodeLayer.Presentation, "copy-flash", 0 ), box.Inflate( CopyFlashValues.Reach ), NodeSpace.Screen,
                new CopyFlashVisual( outline, opacity ) ) );
    }
}
