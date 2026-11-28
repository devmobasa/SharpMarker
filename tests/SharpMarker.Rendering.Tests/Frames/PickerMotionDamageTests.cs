using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Rendering.Tests;

/// <summary>
/// The region picker and the eyedropper follow every pointer motion on the owner thread. A one-pixel move recomposes what changed near the
/// pointer, not the whole output, and every frame it leaves matches a fresh full frame.
/// </summary>
public sealed class PickerMotionDamageTests( ITestOutputHelper output )
{
    private const int OutputWidth = 1280;

    private const int OutputHeight = 800;

    /// <summary>The pixels damage reaches beyond a changed node on each side.</summary>
    private const int DamageMargin = 2;

    /// <summary>
    /// While a region is dragged with the loupe and the readout on, a one-pixel move damages the region's moving edges, the chip and the loupe:
    /// well under a sixth of the output. The frames of a longer drag, across the anchor and into a corner, match fresh full frames.
    /// </summary>
    [Fact]
    public void DraggingARegionDamagesOnlyItsMovingEdgesTheChipAndTheLoupe( )
    {
        var s = Scenario.Start( new( ) { Capture = new( ) { RegionReview = false, ShowRegionLoupe = true } }, size: new( OutputWidth, OutputHeight ) );
        s.App.DirectCapture = true;
        s
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.CaptureSelection );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ),
            new FrozenCaptured( s.Scene.Id, new( new( new string( 'e', 64 ) ), true ), new byte[] { 1 } ) );

        s
            .Press( 200, 150 )
            .Move( 700, 450 );

        Assert.Contains( s.App.Build( ), node => node.Payload is LoupeVisual );
        using var frames = new IncrementalFrames( OutputWidth, OutputHeight );
        frames.Render( s );

        s.Move( 701, 451 );
        var damaged = frames.Render( s );
        output.WriteLine( $"A one-pixel drag damaged {damaged} of {OutputWidth * OutputHeight} pixels." );
        Assert.True( damaged < OutputWidth * OutputHeight / 6, $"A one-pixel drag damaged {damaged} pixels." );

        foreach ( var (x, y) in new[] { (400f, 300f), (150f, 100f), (1270f, 790f), (1271f, 791f), (700f, 450f) } )
        {
            s.Move( x, y );
            frames.Render( s );
        }
    }

    /// <summary>
    /// A region edge between device pixels leaves no seam in the scrim beyond the region's neighbourhood, so moving it recomposes the same
    /// pixels a full frame shows.
    /// </summary>
    [Fact]
    public void ARegionEdgeBetweenPixelsMovesWithoutLeavingASeam( )
    {
        using var frames = new IncrementalFrames( OutputWidth, OutputHeight );
        frames.Render( Scrim( new( 200, 150, 400, 300.5f ) ) );

        var damaged = frames.Render( Scrim( new( 200, 150, 400, 400.5f ) ) );
        Assert.True( damaged < OutputWidth * OutputHeight / 4, $"Moving one edge damaged {damaged} pixels." );
    }

    /// <summary>
    /// Over a board, with the pointer above the bottom quarter, a one-pixel move damages the loupe's old and new panel, not the whole output under
    /// the eyedropper's hint.
    /// </summary>
    [Fact]
    public void MovingTheEyedropperDamagesOnlyTheLoupe( )
    {
        var s = Scenario
            .Start( size: new( OutputWidth, OutputHeight ) )
            .Command( CommandNames.ToggleWhiteboard );

        s.App.OpenColorPicker( );
        s.App.BeginEyedropper( );
        s.Move( 300, 200 );
        Assert.Contains( s.App.Build( ), node => node.Payload is LoupeVisual );
        using var frames = new IncrementalFrames( OutputWidth, OutputHeight );
        frames.Render( s );

        s.Move( 301, 201 );
        var damaged = frames.Render( s );
        output.WriteLine( $"A one-pixel eyedropper move damaged {damaged} of {OutputWidth * OutputHeight} pixels." );
        Assert.True( damaged < 3 * 104 * 128, $"A one-pixel eyedropper move damaged {damaged} pixels." );

        s.Move( 640, 700 );
        frames.Render( s );
    }

    /// <summary>
    /// Dragging the colour picker's wheel recomposes the picker and the status bar's dot of the colour, nothing else, and every frame matches
    /// a fresh full frame: the wheel image is placed on whole device pixels, so a partial repaint gives the same pixels.
    /// </summary>
    [Fact]
    public void DraggingTheColourWheelDamagesOnlyThePicker( )
    {
        var s = Scenario
            .Start( size: new( OutputWidth, OutputHeight ) )
            .Command( CommandNames.ToggleWhiteboard );

        s.App.OpenColorPicker( );
        var picker = s
            .App.Build( )
            .Single( node => node.Payload is ColorPickerVisual ).Bounds;

        var wheel = new PickerRegions( picker ).Wheel;
        s.Press( wheel.Center.X + 10, wheel.Center.Y );
        using var frames = new IncrementalFrames( OutputWidth, OutputHeight );
        frames.Render( s );

        s.Move( wheel.Center.X + 11, wheel.Center.Y + 1 );
        var damaged = frames.Render( s );
        output.WriteLine( $"A one-pixel wheel drag damaged {damaged} pixels; the picker covers {picker.Width * picker.Height}." );
        var status = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.Status ).Bounds;

        Assert.True( damaged <= Rounded( picker ) + Rounded( status ), $"A one-pixel wheel drag damaged {damaged} pixels." );

        foreach ( var (x, y) in new[] { (wheel.Left, wheel.Top), (wheel.Right + 40, wheel.Center.Y), (wheel.Center.X, wheel.Bottom) } )
        {
            s.Move( x, y );
            frames.Render( s );
        }
    }

    /// <summary>A node's area as damage takes it: rounded out to whole pixels with two pixels around it for smoothed edges.</summary>
    private static float Rounded( Rect2 bounds ) => (MathF.Ceiling( bounds.Right ) - MathF.Floor( bounds.Left ) + 2 * DamageMargin) *
                                                    (MathF.Ceiling( bounds.Bottom ) - MathF.Floor( bounds.Top ) + 2 * DamageMargin);

    /// <summary>The region picker's scrim alone over a board, with a hole around <paramref name="region"/>.</summary>
    private static ImmutableArray<DisplayNode> Scrim( Rect2 region ) => ComposerTests.Frame( [],
            new( new( NodeLayer.Overlay, "region-picker", 0 ), new( 0, 0, OutputWidth, OutputHeight ), NodeSpace.Screen,
                new ScreenRegionVisual( region, null ) ), backdrop: new( new Rgba( 250, 250, 250 ), null ) );
}
