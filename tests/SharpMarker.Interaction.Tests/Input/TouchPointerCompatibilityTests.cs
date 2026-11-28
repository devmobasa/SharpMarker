using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchPointerCompatibilityTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void UnjoinedSequencesEmitTheExactAdapterEventsIncludingSecondaryTransitionsAndIdReuse( bool ordinary )
    {
        var policy = ordinary ? TouchPressPolicy.Ordinary : TouchPressPolicy.Provisional;
        var sink = new Sink( policy );
        var recognizer = new TouchRecognizer( new( new ManualTimeProvider( ) ), sink );
        var adapter = new OneFingerTouchAdapter( );
        var expected = new List<InputEvent>( );
        void Receive( TouchPointerEvents events )
        {
            if ( events.First is { } first )
            {
                expected.Add( first );
            }

            if ( events.Second is { } second )
            {
                expected.Add( second );
            }
        }

        TouchFrame[] frames =
        [
            Frame( 1, TouchPhase.Down, 300, false ), Frame( 1, TouchPhase.Motion, 309, false ),
            Frame( 2, TouchPhase.Down, 500, false ), Frame( 2, TouchPhase.Up, 500, false ),
            new( 0, 1, 0, [], Modifiers.Ctrl, true ), Frame( 1, TouchPhase.Up, 309, false ),
            Frame( 1, TouchPhase.Down, 350, false ), Frame( 1, TouchPhase.Up, 350, false )
        ];

        foreach ( var frame in frames )
        {
            adapter.Translate( frame, Receive );
            recognizer.Translate( frame );
        }

        Assert.Equal( expected, sink.Events );
    }

    [Fact]
    public void ExpiringAProvisionalJoinWindowDoesNotFlushMotionBeforeItsBoundary( )
    {
        var clock = new InteractionClock( new ManualTimeProvider( ) );
        var sink = new Sink( TouchPressPolicy.Provisional );
        var recognizer = new TouchRecognizer( clock, sink );
        recognizer.Translate( Frame( 1, TouchPhase.Down, 300, false ) );
        recognizer.Translate( Frame( 1, TouchPhase.Motion, 305, false ) );
        var afterWindow = clock.After( 0, TimeSpan.FromMilliseconds( 121 ) );
        recognizer.Translate( new( afterWindow, 1, 0,
            [new( 1, 42, new( 320, 300 ), TouchPhase.Motion, afterWindow, 20 )], Modifiers.Ctrl, true ) );

        Assert.Equal( 3, sink.Events.Count );
        var motion = Assert.IsType<PointerMoved>( sink.Events[2] );
        Assert.Equal( new Point2( 320, 300 ), motion.Position );
        Assert.Equal( afterWindow, motion.Timestamp );
    }

    [Fact]
    public void DeferredPressRetainsItsOriginalTimestampPointAndModifiers( )
    {
        var clock = new InteractionClock( new ManualTimeProvider( ) );
        var sink = new Sink( TouchPressPolicy.Deferred );
        var recognizer = new TouchRecognizer( clock, sink );
        recognizer.Translate( new( 10, 1, 0, [new( 1, 42, new( 300, 300 ), TouchPhase.Down, 10, 0 )], Modifiers.Ctrl, false ) );
        recognizer.Tick( clock.After( 10, TimeSpan.FromMilliseconds( 120 ) ) );
        var press = Assert.IsType<PointerButton>( sink.Events[1] );

        Assert.Equal( 10, press.Timestamp );
        Assert.Equal( new Point2( 300, 300 ), press.Position );
        Assert.Equal( Modifiers.Ctrl, press.Mods );
        Assert.True( press.Pressed );
    }

    private static TouchFrame Frame( int id, TouchPhase phase, float x, bool boundary ) =>
        new( 0, 1, 0, [new( id, 42, new( x, 300 ), phase, 0, 0 )], Modifiers.Ctrl, boundary );

    private sealed class Sink( TouchPressPolicy policy ) : ITouchRecognitionSink
    {
        public void Tap( TouchTap input )
        {
        }

        public void LongPress( long timestamp, Point2 point, Modifiers mods ) => throw new InvalidOperationException( "No eligible hold." );

        internal List<InputEvent> Events { get; } = [];

        public SurfaceId Owner => new( "canvas" );

        public bool CanLongPress => true;

        public TouchPressPolicy Classify( Point2 point, Modifiers mods ) => policy;

        public bool OwnsPress( Point2 point, Modifiers mods ) => true;

        public void Pointer( TouchPointerEvents events )
        {
            if ( events.First is { } first )
            {
                Events.Add( first );
            }

            if ( events.Second is { } second )
            {
                Events.Add( second );
            }
        }

        public void RetractPress( ) => throw new InvalidOperationException( "An unjoined sequence must not retract." );

        public void View( ViewGestureEvent input ) => throw new InvalidOperationException( "An unjoined sequence must not change the view." );
    }
}
