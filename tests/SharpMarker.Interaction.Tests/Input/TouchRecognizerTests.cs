using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchRecognizerTests
{
    [Theory]
    [InlineData( 23, 0, false )]
    [InlineData( 24, 0, true )]
    [InlineData( 0, 15, false )]
    [InlineData( 0, 16, true )]
    public void ExactSpanAndCentroidThresholdsDecideTheFirstViewFrame( float spanChange, float travel, bool starts )
    {
        var sink = new Sink( );
        var recognizer = new TouchRecognizer( new( new ManualTimeProvider( ) ), sink );
        recognizer.Translate( Frame( TouchPhase.Down, 300, 500 ) );
        recognizer.Translate( Frame( TouchPhase.Motion, 300 + travel - spanChange / 2, 500 + travel + spanChange / 2 ) );

        Assert.Equal( starts, sink.Last is ViewGestureStarted );
    }

    [Fact]
    public void StartCatchesUpAndFollowingFramesClampScaleAndRebaseSmallSpans( )
    {
        var sink = new Sink( );
        var recognizer = new TouchRecognizer( new( new ManualTimeProvider( ) ), sink );
        recognizer.Translate( Frame( TouchPhase.Down, 300, 500 ) );
        recognizer.Translate( Frame( TouchPhase.Motion, 280, 520 ) );
        var started = Assert.IsType<ViewGestureStarted>( sink.Last );
        Assert.Equal( 1.2f, started.Scale );
        Assert.Equal( new Point2( 400, 300 ), started.PreviousCentroid );
        recognizer.Translate( Frame( TouchPhase.Motion, 200, 600 ) );
        Assert.Equal( 1.25f, Assert.IsType<ViewGestureUpdated>( sink.Last ).Scale );
        recognizer.Translate( Frame( TouchPhase.Motion, 350, 450 ) );
        Assert.Equal( 0.8f, Assert.IsType<ViewGestureUpdated>( sink.Last ).Scale );
        recognizer.Translate( Frame( TouchPhase.Motion, 395, 405 ) );
        Assert.Equal( 1, Assert.IsType<ViewGestureUpdated>( sink.Last ).Scale );
        recognizer.Translate( Frame( TouchPhase.Motion, 380, 420 ) );
        Assert.Equal( 1, Assert.IsType<ViewGestureUpdated>( sink.Last ).Scale );
        recognizer.Translate( Frame( TouchPhase.Motion, 378, 422 ) );
        Assert.Equal( 1.1f, Assert.IsType<ViewGestureUpdated>( sink.Last ).Scale );
    }

    [Fact]
    public void CoalescedExcursionPreventsAJoinEvenWhenTheFingerReturnedToItsDownPoint( )
    {
        var sink = new Sink( );
        var recognizer = new TouchRecognizer( new( new ManualTimeProvider( ) ), sink );
        recognizer.Translate( new( 0, 1, 0, [new( 1, 42, new( 300, 300 ), TouchPhase.Down, 0, 0 )], Modifiers.None, false ) );
        recognizer.Translate( new( 0, 1, 0, [new( 1, 42, new( 300, 300 ), TouchPhase.Motion, 0, 9 )], Modifiers.None, false ) );
        recognizer.Translate( new( 0, 1, 0, [new( 2, 42, new( 500, 300 ), TouchPhase.Down, 0, 0 )], Modifiers.None, true ) );
        recognizer.Translate( Frame( TouchPhase.Motion, 280, 520 ) );
        Assert.Null( sink.Last );
        Assert.Equal( 0, sink.Retractions );
    }

    [Fact]
    public void MotionPublishesOnlyAtTheCompleteFrameAndIdleDeadlineChecksAllocateNothing( )
    {
        var sink = new Sink( );
        var recognizer = new TouchRecognizer( new( new ManualTimeProvider( ) ), sink );
        recognizer.Translate( Frame( TouchPhase.Down, 300, 500 ) );
        recognizer.Translate( Frame( TouchPhase.Motion, 280, 520 ) with { IsBoundary = false } );
        Assert.Null( sink.Last );
        recognizer.Translate( new( 0, 1, 0, [], Modifiers.None, true ) );
        Assert.IsType<ViewGestureStarted>( sink.Last );

        for ( var index = 0; index < WarmSteps; index++ )
        {
            recognizer.Tick( 0 );
            _ = recognizer.Deadline;
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < Steps; index++ )
        {
            recognizer.Tick( 0 );
            _ = recognizer.Deadline;
        }

        Assert.Equal( 0, GC.GetAllocatedBytesForCurrentThread( ) - before );
    }

    [Fact]
    public void SteadyTwoFingerMotionFitsOneFrameBufferSemanticUpdateAndViewportRecord( )
    {
        var sink = new Sink( );
        var recognizer = new TouchRecognizer( new( new ManualTimeProvider( ) ), sink );
        recognizer.Translate( Frame( TouchPhase.Down, 300, 500 ) );
        recognizer.Translate( Frame( TouchPhase.Motion, 280, 520 ) );
        for ( var index = 0; index < WarmSteps; index++ )
        {
            recognizer.Translate( Frame( TouchPhase.Motion, 280 + index, 520 + index ) );
            AllocateBudget( index );
        }

        var before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < Steps; index++ )
        {
            recognizer.Translate( Frame( TouchPhase.Motion, 280 + index, 520 + index ) );
        }

        var actual = GC.GetAllocatedBytesForCurrentThread( ) - before;
        before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < Steps; index++ )
        {
            AllocateBudget( index );
        }

        var budget = GC.GetAllocatedBytesForCurrentThread( ) - before;
        Assert.True( actual <= budget, $"{actual} bytes exceeds frame + samples + update + viewport budget {budget}" );
        Assert.Equal( 1, sink.Retractions );
    }

    private const int Steps = 1000;

    private const int WarmSteps = 100;

    private static TouchFrame Frame( TouchPhase phase, float left, float right ) => new( 0, 1, 0,
        [new( 1, 42, new( left, 300 ), phase, 0, 0 ), new( 2, 42, new( right, 300 ), phase, 0, 0 )], Modifiers.None, true );

    private static void AllocateBudget( int index )
    {
        GC.KeepAlive( Frame( TouchPhase.Motion, 280 + index, 520 + index ) );
        GC.KeepAlive( new ViewGestureUpdated( 0, 1, new( "canvas" ), new( 400, 300 ), new( 401, 300 ), 1 ) );
        GC.KeepAlive( new Viewport( new( 800, 600 ) ) );
    }

    private sealed class Sink : ITouchRecognitionSink
    {
        public SurfaceId Owner => new( "canvas" );

        public bool CanLongPress => true;

        internal ViewGestureEvent? Last { get; private set; }

        internal int Retractions { get; private set; }

        private Viewport _view = new( new( 800, 600 ) );

        public TouchPressPolicy Classify( Point2 point, Modifiers mods ) => TouchPressPolicy.Provisional;

        public bool OwnsPress( Point2 point, Modifiers mods ) => true;

        public void Pointer( TouchPointerEvents events )
        {
        }

        public void RetractPress( ) => Retractions++;

        public void Tap( TouchTap input )
        {
        }

        public void LongPress( long timestamp, Point2 point, Modifiers mods ) => throw new InvalidOperationException( "No eligible hold." );

        public void View( ViewGestureEvent input )
        {
            Last = input;
            if ( input is ViewGestureUpdated updated )
            {
                _view = _view.TransformTouch( updated.PreviousCentroid, updated.Centroid, _view.Zoom * updated.Scale, true );
            }
        }
    }
}
