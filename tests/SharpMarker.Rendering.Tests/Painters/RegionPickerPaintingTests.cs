using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The region picker's chrome: while Space has it choose windows, every listed window is framed faintly and the chosen one outlined in the
/// accent; while a region is dragged with the loupe on, the size chip and the loupe both stay readable.
/// </summary>
public sealed class RegionPickerPaintingTests
{
    private static readonly SKColor Accent = new( 32, 114, 213 );

    /// <summary>The size chip's own panel colour, which nothing else in a dragged picker's frame uses.</summary>
    private static readonly SKColor ChipPanel = new( 24, 25, 28 );

    private const int LightChannel = 200;

    private const int MinimumTextPixels = 20;

    /// <summary>The chip is 112 by 24 pixels; its rounded corners and edges may lose a pixel to smoothing, but not more.</summary>
    private const float WholeChipWidth = 110;

    private const float WholeChipHeight = 22;

    private const int SweepSteps = 15;

    [Fact]
    public void ChoosingWindowsFramesEachWindowAndOutlinesTheChosenOne( )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, decodedAssets: _ => null );
        using var pixels = new SKBitmap( 800, 600, SKColorType.Bgra8888, SKAlphaType.Premul );
        var s = Picking( new( ) { RegionReview = false } );
        s.App.ShowPickerWindows( Assert.Single( s.Effects.OfType<ListWindows>( ) )
            .Picker, [new( new( 100, 100, 300, 300 ) ), new( new( 400, 100, 600, 300 ) )] );

        s
            .Move( 150, 150 )
            .Key( TestKeys.Space );

        composer.Render( pixels, Picker( s ), s.App.State.Viewport, 1, forceFull: true );

        // The chosen window's accent outline, inside its edge; the other window's faint white frame, half a pixel inside its edge.
        Assert.Equal( Accent, pixels.GetPixel( 101, 200 ) );
        var faint = pixels.GetPixel( 400, 200 );
        Assert.True( faint.Red > pixels.GetPixel( 410, 200 ).Red + 20, $"The other window has no frame: {faint}" );
        Assert.Equal( faint, pixels.GetPixel( 500, 100 ) );
    }

    /// <summary>
    /// With the loupe on, a drag shows the size chip clear of the loupe, whole and readable, wherever the pointer is: in the open, by the
    /// bottom-right corner where both flip, by the top-left corner, along the right and bottom edges, and near the top of a short output,
    /// where neither the slot below the loupe nor the one above it fits.
    /// </summary>
    [Theory]
    [InlineData( 800, 600, 100, 100, 300, 200 )]
    [InlineData( 800, 600, 500, 300, 780, 590 )]
    [InlineData( 800, 600, 200, 200, 30, 30 )]
    [InlineData( 800, 600, 500, 100, 780, 150 )]
    [InlineData( 800, 600, 100, 300, 300, 590 )]
    [InlineData( 800, 150, 600, 100, 300, 30 )]
    public void TheSizeChipStaysClearOfTheLoupe( int width, int height, float fromX, float fromY, float toX, float toY )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, decodedAssets: _ => null );
        using var pixels = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        var s = Picking( new( ) { RegionReview = false, ShowRegionLoupe = true }, new( width, height ) );
        s
            .Press( fromX, fromY )
            .Move( toX, toY );

        AssertChipClear( composer, pixels, s, new( toX, toY ) );
    }

    /// <summary>
    /// The same holds at every pointer position on short, narrow and small outputs, whose height or width leaves no room to stack the chip and
    /// the loupe: the chip is whole, readable, clear of the loupe and off the pointer. Where nothing keeps both clear, the loupe gives way.
    /// </summary>
    [Theory]
    [InlineData( 800, 150 )]
    [InlineData( 180, 600 )]
    [InlineData( 180, 150 )]
    [InlineData( 300, 170 )]
    [InlineData( 130, 100 )]
    public void AtEveryPointerPositionTheSizeChipStaysClearOfTheLoupeAndThePointer( int width, int height )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text, decodedAssets: _ => null );
        using var pixels = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        var s = Picking( new( ) { RegionReview = false, ShowRegionLoupe = true }, new( width, height ) );
        s.Press( 1, 1 );
        for ( var row = 0; row < SweepSteps; row++ )
        {
            for ( var column = 0; column < SweepSteps; column++ )
            {
                var pointer = new Point2( Step( column, width ), Step( row, height ) );
                s.Move( pointer.X, pointer.Y );
                AssertChipClear( composer, pixels, s, pointer );
            }
        }
    }

    /// <summary>The <paramref name="index"/>th of evenly spaced whole positions across <paramref name="extent"/>, two pixels in from each edge.</summary>
    private static float Step( int index, int extent ) => MathF.Round( 2 + index * (extent - 4) / (SweepSteps - 1f) );

    /// <summary>Paints the picker's frame and checks, by its pixels, that its size chip is whole, readable, clear of the loupe and off the pointer.</summary>
    private static void AssertChipClear( FrameComposer composer, SKBitmap pixels, Scenario s, Point2 pointer )
    {
        var frame = Picker( s );
        var loupe = frame.SingleOrDefault( node => node.Payload is LoupeVisual )?.Bounds;

        composer.Render( pixels, frame, s.App.State.Viewport, 1, forceFull: true );
        var chip = Bounds( pixels, ChipPanel );
        var at = $"at {pointer} on {pixels.Width} × {pixels.Height}";
        Assert.True( chip is { Width: >= WholeChipWidth, Height: >= WholeChipHeight }, $"The size chip {chip} is not whole {at}." );
        Assert.False( loupe is { } panel && Overlaps( chip, panel ), $"The size chip {chip} lies under the loupe {loupe} {at}." );
        Assert.True( LightPixels( pixels, chip ) > MinimumTextPixels, $"The size text is not readable {at}." );
        Assert.False( chip.Contains( pointer ), $"The size chip {chip} covers the pointer {at}." );
    }

    private static Scenario Picking( CaptureConfig capture, Size2? size = null )
    {
        var s = Scenario.Start( new( ) { Capture = capture }, size: size );
        s.App.DirectCapture = true;
        s.Command( CommandNames.CaptureSelection );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ),
            new FrozenCaptured( s.Scene.Id, new( new( new string( 'e', 64 ) ), true ), new byte[] { 1 } ) );

        return s;
    }

    private static ImmutableArray<DisplayNode> Picker( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Payload is ScreenRegionVisual or LoupeVisual )
        .ToImmutableArray( );

    /// <summary>The smallest rectangle around every pixel of exactly <paramref name="color"/>; empty when there is none.</summary>
    private static Rect2 Bounds( SKBitmap pixels, SKColor color )
    {
        var (left, top, right, bottom) = (pixels.Width, pixels.Height, 0, 0);
        for ( var y = 0; y < pixels.Height; y++ )
        {
            for ( var x = 0; x < pixels.Width; x++ )
            {
                if ( pixels.GetPixel( x, y ) == color )
                {
                    (left, top) = (Math.Min( left, x ), Math.Min( top, y ));
                    (right, bottom) = (Math.Max( right, x + 1 ), Math.Max( bottom, y + 1 ));
                }
            }
        }

        return right <= left ? default : new( left, top, right, bottom );
    }

    private static bool Overlaps( Rect2 a, Rect2 b ) => a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

    private static int LightPixels( SKBitmap pixels, Rect2 area )
    {
        var count = 0;
        for ( var y = ( int ) area.Top; y < ( int ) area.Bottom; y++ )
        {
            for ( var x = ( int ) area.Left; x < ( int ) area.Right; x++ )
            {
                if ( pixels.GetPixel( x, y ) is { Red: > LightChannel, Green: > LightChannel, Blue: > LightChannel } )
                {
                    count++;
                }
            }
        }

        return count;
    }
}
