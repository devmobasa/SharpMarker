using SharpMarker.Domain;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>A moved board fills the output, and its drawings move with it, through every path the composer paints by.</summary>
public sealed class MovedBoardTests
{
    private static readonly Rgba Board = new( 12, 13, 16 );

    private static readonly Rgba Ink = new( 20, 40, 200 );

    [Fact]
    public void AMovedBoardFillsTheOutputAndItsDrawingsMoveWithIt( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var frame = ComposerTests.Frame( [ComposerTests.Box( 500, 380, Ink )], background: new BoardBackground( Board ) );

        composer.Render( pixels, frame, new Viewport( new( 400, 300 ) ) { Offset = new( 400, 300 ) } );

        Assert.Equal( new SKColor( 12, 13, 16 ), pixels.GetPixel( 2, 2 ) );
        Assert.Equal( new SKColor( 12, 13, 16 ), pixels.GetPixel( 398, 298 ) );
        Assert.Equal( new SKColor( 20, 40, 200 ), pixels.GetPixel( 115, 90 ) );
    }

    [Fact]
    public void ZoomingAMovedBoardMagnifiesItWhereItStands( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var pixels = ComposerTests.Target( );
        var frame = ComposerTests.Frame( [ComposerTests.Box( 500, 380, Ink )], background: new BoardBackground( Board ) );
        var viewport = new Viewport( new( 400, 300 ) ) { Offset = new( 400, 300 ) }.ZoomAt( 2, new( 0, 0 ) );

        composer.Render( pixels, frame, viewport );

        Assert.Equal( new SKColor( 20, 40, 200 ), pixels.GetPixel( 230, 180 ) );
        Assert.Equal( new SKColor( 12, 13, 16 ), pixels.GetPixel( 398, 298 ) );
    }

    /// <summary>Moving the board again shifts the pixels already painted, which must land where a fresh paint puts them.</summary>
    [Fact]
    public void MovingTheBoardAgainPaintsWhatAFreshFrameWould( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var frame = ComposerTests.Frame( [ComposerTests.Box( 200, 150, Ink ), ComposerTests.Box( 260, 120 )], background: new BoardBackground( Board ) );
        var start = new Viewport( new( 400, 300 ) ) { Offset = new( 30, 10 ) };
        var moved = start.MoveBoard( new( -12, 7 ) );
        using var reused = new FrameComposer( text );
        using var reusedPixels = ComposerTests.Target( );
        reused.Render( reusedPixels, frame, start );
        reused.Render( reusedPixels, frame, moved );
        using var fresh = new FrameComposer( text );
        using var freshPixels = ComposerTests.Target( );

        fresh.Render( freshPixels, frame, moved );

        Assert.True( reusedPixels
            .Bytes.AsSpan( )
            .SequenceEqual( freshPixels.Bytes ) );
    }
}
