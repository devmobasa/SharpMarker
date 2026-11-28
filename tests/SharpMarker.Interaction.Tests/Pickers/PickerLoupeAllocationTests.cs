using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The region picker and the eyedropper build a frame for every pointer motion on the owner thread. What they add to a frame is small, does
/// not grow with the scene, and is not made again while the pointer rests.
/// </summary>
public sealed class PickerLoupeAllocationTests( ITestOutputHelper output )
{
    private static readonly AssetId Pixels = new( new string( 'e', 64 ) );

    [Theory]
    [InlineData( "region-drag" )]
    [InlineData( "region-windows" )]
    [InlineData( "eyedropper" )]
    public void FramesWhileThePointerMovesHaveSmallSceneIndependentAllocation( string gesture )
    {
        var small = Measure( gesture, 10 );
        var large = Measure( gesture, 10_000 );
        output.WriteLine( $"{gesture}: 100 motions and frames: {small} bytes at 10 shapes; {large} at 10,000" );

        Assert.True( large < 400_000, $"{gesture}: {large} bytes" );
        Assert.True( large <= small + 65_536, $"{gesture}: {small} bytes at 10 shapes; {large} at 10,000" );
    }

    /// <summary>The readout's text and the windows placed on screen are kept between frames while nothing they show has changed.</summary>
    [Fact]
    public void ARestingPointerReusesTheReadoutAndTheWindowsOnScreen( )
    {
        var s = Picking( Scenario.Start( new( ) { Capture = new( ) { RegionReview = false } } ) );
        s.App.ShowPickerWindows( s
            .Effects.OfType<ListWindows>( )
            .Last( )
            .Picker, [new( new( 100, 100, 300, 300 ) ), new( new( 400, 100, 600, 300 ) )] );

        s
            .Move( 150, 150 )
            .Key( TestKeys.Space );

        var first = Visual( s );
        var second = Visual( s );

        Assert.Same( first.Size, second.Size );
        Assert.True( first.Candidates == second.Candidates );
    }

    private static long Measure( string gesture, int count )
    {
        var session = Session.Create( );
        var style = session.Tools.StyleFor( Tool.Pen );
        var shapes = Enumerable
            .Range( 0, count )
            .Select( index => ( Shape ) new RectangleShape
            {
                Id = ShapeId.New( ),
                Style = style,
                Placement = new( new( 20_000 + index * 200, 20_000 ), 0 ),
                Size = new( 100, 50 )
            } )
            .ToImmutableArray( );

        session = session with { Document = session.Document with { Scenes = [session.Document.Scenes[0] with { Shapes = shapes }] } };
        var capture = new CaptureConfig { RegionReview = false, ShowRegionLoupe = true };
        var s = Scenario.Start( new( ) { Capture = capture }, session );
        if ( gesture == "eyedropper" )
        {
            s.Command( CommandNames.ToggleWhiteboard );
            s.App.OpenColorPicker( );
            s.App.BeginEyedropper( );
        }
        else
        {
            Picking( s );
            s.App.ShowPickerWindows( s
                .Effects.OfType<ListWindows>( )
                .Last( )
                .Picker, [new( new( 100, 100, 300, 300 ) ), new( new( 400, 100, 600, 300 ) )] );

            _ = gesture == "region-drag" ? s.Press( 50, 50 ) : s.Key( TestKeys.Space );
        }

        var inputs = Enumerable
            .Range( 0, 100 )
            .Select( index => new PointerMoved( index, new( 120 + index * 4, 150 + index % 3 ), PointerButtons.Left, Modifiers.None ) )
            .ToArray( );

        foreach ( var input in inputs.Take( 8 ) )
        {
            s.App.Handle( input );
            s.App.Build( );
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        foreach ( var input in inputs )
        {
            s.App.Handle( input );
            s.App.Build( );
        }

        return GC.GetAllocatedBytesForCurrentThread( ) - before;
    }

    private static Scenario Picking( Scenario s )
    {
        s.App.DirectCapture = true;
        s.Command( CommandNames.CaptureSelection );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );

        return s;
    }

    private static ScreenRegionVisual Visual( Scenario s ) => ( ScreenRegionVisual ) s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.RegionPicker ).Payload;
}
