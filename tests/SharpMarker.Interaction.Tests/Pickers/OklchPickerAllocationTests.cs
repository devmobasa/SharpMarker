using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Dragging the colour picker's wheel builds a frame for every pointer motion on the owner thread. Every colour the picker previews costs
/// the same, through the style preview, the toolbar and the status bar, so a wheel motion allocates about what an Opacity motion does: the
/// wheel's work, its read-outs and the hex text add little, and nothing grows with the scene.
/// </summary>
public sealed class OklchPickerAllocationTests( ITestOutputHelper output )
{
    private const int Motions = 100;

    private const int Warmup = 8;

    /// <summary>What a hundred wheel motions may add to as many Opacity motions, or a scene of 10,000 shapes to one of 10.</summary>
    private const long AllowanceBytes = 65_536;

    [Fact]
    public void WheelDragFramesHaveSmallSceneIndependentAllocation( )
    {
        var small = Measure( 10, wheel: true );
        var large = Measure( 10_000, wheel: true );
        var opacity = Measure( 10_000, wheel: false );
        output.WriteLine( $"{Motions} wheel motions and frames: {small} bytes at 10 shapes; {large} at 10,000; Opacity motions {opacity}" );

        Assert.True( large <= opacity + AllowanceBytes, $"Wheel motions {large} bytes; Opacity motions {opacity}" );
        Assert.True( large <= small + AllowanceBytes, $"{small} bytes at 10 shapes; {large} at 10,000" );
    }

    /// <summary>The bytes a hundred motions and frames allocate, dragging the wheel or the Opacity slider, over this many shapes.</summary>
    private static long Measure( int count, bool wheel )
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
        var s = Scenario.Start( session: session, size: new( 1280, 900 ) );
        s.App.OpenColorPicker( );
        var regions = OklchPickerTests.Regions( s );
        var area = wheel ? regions.Wheel : regions.Track( PickerSlider.Alpha );
        s.Press( area.Center.X, area.Center.Y );
        var inputs = Enumerable
            .Range( 0, Motions )
            .Select( index => new PointerMoved( index, new( area.Left + index % 60 * 2, area.Center.Y + index % 7 ), PointerButtons.Left,
                Modifiers.None ) )
            .ToArray( );

        foreach ( var input in inputs.Take( Warmup ) )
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
}
