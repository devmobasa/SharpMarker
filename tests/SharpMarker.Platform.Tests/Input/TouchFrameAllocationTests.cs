using global::Wayland;
using global::Wayland.SourceGenerator;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TouchFrameAllocationTests( ITestOutputHelper output )
{
    private const int WarmSteps = 20;

    private const int Steps = 100;

    [Fact]
    public void SteadyMotionAllocatesOnlyAFrameItsOwnedSamplesAndTheExistingPointerEvent( )
    {
        var motions = 0;
        var sink = new TouchPointerSink( input =>
        {
            if ( input is PointerMoved )
            {
                motions++;
            }
        } );

        using var client = new TouchFrameClient( sink.Handle );
        WlTouch.IEvents touch = client.Seat;
        touch.OnDown( 1, 0, client.Surface.Surface, 1, new WlFixed( 100 ), new WlFixed( 120 ) );
        for ( var step = 0; step < WarmSteps; step++ )
        {
            Move( touch, step );
            AllowedObjects( step );
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var step = 0; step < Steps; step++ )
        {
            Move( touch, step );
        }

        var actual = GC.GetAllocatedBytesForCurrentThread( ) - before;
        before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var step = 0; step < Steps; step++ )
        {
            AllowedObjects( step );
        }

        var budget = GC.GetAllocatedBytesForCurrentThread( ) - before;
        output.WriteLine( $"{Steps} touch motions: {actual} bytes; frame + owned sample buffer + pointer event: {budget} bytes" );
        Assert.Equal( 1 + WarmSteps + Steps, motions );
        Assert.True( actual <= budget, $"{actual} bytes exceeds {budget}" );
    }

    private static void Move( WlTouch.IEvents touch, int step )
    {
        touch.OnMotion( 0, 1, new WlFixed( 100 + step ), new WlFixed( 120 ) );
        touch.OnFrame( );
    }

    /// <summary>The permitted allocation, measured on this runtime rather than assuming its object headers or record sizes.</summary>
    private static void AllowedObjects( int step )
    {
        var frame = new TouchFrame( step, 1, 0, [new( 1, 42, new( 100 + step, 120 ), TouchPhase.Motion, step, step )], Modifiers.None, true );
        var pointer = new PointerMoved( step, new( 100 + step, 120 ), PointerButtons.Left, Modifiers.None ) { Origin = PointerOrigin.Touch };
        GC.KeepAlive( frame );
        GC.KeepAlive( pointer );
    }
}
