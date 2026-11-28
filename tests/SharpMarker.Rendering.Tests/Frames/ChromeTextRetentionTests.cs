using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// Chrome whose payload changes every frame, as a fading chip or a picker while hue and chroma are dragged, keeps the text it shows: the
/// composer lays its labels out once and reuses them on each repaint, instead of shaping them again every frame.
/// </summary>
public sealed class ChromeTextRetentionTests
{
    private const int WarmupFrames = 10;

    private const int MeasuredFrames = 30;

    /// <summary>Thirty composed frames of damage lists and results: a fraction of shaping the labels again (several KB a frame).</summary>
    private const long FramesBudgetBytes = 48 * 1024;

    [Fact]
    public void AFadingChipKeepsItsLabelLaidOut( )
    {
        var frames = Enumerable
            .Range( 0, MeasuredFrames )
            .Select( index => Chrome( new( new( NodeLayer.Chrome, "chip", 0 ), new( 40, 40, 240, 70 ), NodeSpace.Screen,
                new ChipVisual( "Rectangle recognized", 1 - index * 0.02f ) ) ) )
            .ToArray( );

        var bytes = ComposedBytes( frames );

        Assert.True( bytes < FramesBudgetBytes, $"{MeasuredFrames} frames of a fading chip allocated {bytes} bytes." );
    }

    [Fact]
    public void ThePickerKeepsItsLabelsLaidOutWhileHueAndChromaAreDragged( )
    {
        var frames = Enumerable
            .Range( 0, MeasuredFrames )
            .Select( index => Chrome( ColorWheelPaintingTests.PickerNode( new Oklch( 0.6, 0.02 + index * 0.004, index * 12 ) ) ) )
            .ToArray( );

        var bytes = ComposedBytes( frames );

        Assert.True( bytes < FramesBudgetBytes, $"{MeasuredFrames} frames of a dragged picker allocated {bytes} bytes." );
    }

    private static ImmutableArray<DisplayNode> Chrome( DisplayNode node ) => ComposerTests.Frame( [], node );

    /// <summary>The bytes the composer allocates over the frames, once each has been composed and the labels laid out.</summary>
    private static long ComposedBytes( ImmutableArray<DisplayNode>[] frames )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var composer = new FrameComposer( text );
        using var target = new SkiaSharp.SKBitmap( 800, 800, SkiaSharp.SKColorType.Rgba8888, SkiaSharp.SKAlphaType.Premul );
        var viewport = new Viewport( new( 800, 800 ) );
        for ( var index = 0; index < WarmupFrames; index++ )
        {
            composer.Render( target, frames[index], viewport );
        }

        return AllocationMeasurement.Minimum( ( ) =>
        {
            foreach ( var frame in frames )
            {
                composer.Render( target, frame, viewport );
            }
        } );
    }
}
