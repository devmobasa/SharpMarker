using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchTapRecognitionTests
{
    private const int Steps = 1000;

    [Fact]
    public void OneFingerMotionEmitsOneCombinedUpdateAtEachBoundary( )
    {
        var sink = new Sink( );
        var recognizer = new TouchRecognizer( new( new ManualTimeProvider( ) ), sink, new( true, OneFingerMovesView: true ) );
        recognizer.Translate( Frame( 1, TouchPhase.Down ) );
        recognizer.Translate( new( 0, 1, 0, [new( 1, 42, new( 320, 300 ), TouchPhase.Motion, 0, 20 )], Modifiers.None, false ) );
        Assert.Equal( 0, sink.Views );
        recognizer.Translate( new( 0, 1, 0, [], Modifiers.None, true ) );
        Assert.Equal( 1, sink.Views );
        var started = Assert.IsType<ViewGestureStarted>( sink.LastView );
        Assert.Equal( new Point2( 300, 300 ), started.PreviousCentroid );
        Assert.Equal( new Point2( 320, 300 ), started.Centroid );
        recognizer.Translate( new( 0, 1, 0,
            [new( 1, 42, new( 330, 300 ), TouchPhase.Motion, 0, 30 ), new( 1, 42, new( 340, 300 ), TouchPhase.Motion, 0, 40 )],
            Modifiers.None, true ) );

        Assert.Equal( 2, sink.Views );
        var updated = Assert.IsType<ViewGestureUpdated>( sink.LastView );
        Assert.Equal( new Point2( 320, 300 ), updated.PreviousCentroid );
        Assert.Equal( new Point2( 340, 300 ), updated.Centroid );
        Assert.Equal( 1, updated.Scale );
    }

    [Fact]
    public void OrderedPhysicalLiftTimesDecideATapEvenIfItsFrameBoundaryArrivesLater( )
    {
        var sink = new Sink( );
        var time = new ManualTimeProvider( );
        var recognizer = new TouchRecognizer( new( time ), sink );
        recognizer.Translate( Frame( 1, TouchPhase.Down ) );
        recognizer.Translate( Frame( 2, TouchPhase.Down ) );
        var firstUp = time.TimestampFrequency * 170 / 1000;
        var lastUp = time.TimestampFrequency * 250 / 1000;
        var boundary = time.TimestampFrequency * 251 / 1000;
        recognizer.Translate( new( boundary, 1, 0,
            [new( 1, 42, new( 300, 300 ), TouchPhase.Up, firstUp, 0 ), new( 2, 42, new( 500, 300 ), TouchPhase.Up, lastUp, 0 )],
            Modifiers.None, true ) );

        Assert.Equal( 1, sink.Taps );
        Assert.Equal( lastUp, sink.Last!.Timestamp );
    }

    [Theory]
    [InlineData( 2 )]
    [InlineData( 3 )]
    public void TapIsOneOwnedSemanticRecordOnTheFinalLiftEvenWithinOnePhysicalFrame( int fingers )
    {
        var sink = new Sink( );
        var recognizer = new TouchRecognizer( new( new ManualTimeProvider( ) ), sink, new( true, ThreeFingerTapRedo: true ) );
        for ( var id = 1; id <= fingers; id++ )
        {
            recognizer.Translate( Frame( id, TouchPhase.Down ) );
        }

        for ( var id = 1; id < fingers; id++ )
        {
            recognizer.Translate( Frame( id, TouchPhase.Up ) );
            Assert.Null( sink.Last );
        }

        recognizer.Translate( Frame( fingers, TouchPhase.Up ) );
        var tap = Assert.IsType<TouchTap>( sink.Last );
        Assert.Equal( fingers, tap.Fingers );
        Assert.Equal( 1, tap.Gesture );
        Assert.Equal( new SurfaceId( "canvas" ), tap.Owner );
        Assert.Equal( new Point2( 400, 300 ), tap.Position );
        Assert.False( recognizer.Recognizing );
        recognizer.Translate( Frame( fingers, TouchPhase.Up ) );
        Assert.Equal( 1, sink.Taps );
    }

    [Fact]
    public void FinalLiftAllocatesOnlyTheTapRecord( )
    {
        var sink = new Sink( );
        var clock = new InteractionClock( new ManualTimeProvider( ) );
        var recognizers = new TouchRecognizer[Steps];
        for ( var index = 0; index < Steps; index++ )
        {
            var recognizer = new TouchRecognizer( clock, sink );
            recognizer.Translate( Frame( 1, TouchPhase.Down ) );
            recognizer.Translate( Frame( 2, TouchPhase.Down ) );
            recognizer.Translate( Frame( 1, TouchPhase.Up ) );
            recognizers[index] = recognizer;
        }

        var final = Frame( 2, TouchPhase.Up );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        foreach ( var recognizer in recognizers )
        {
            recognizer.Translate( final );
        }

        var actual = GC.GetAllocatedBytesForCurrentThread( ) - before;
        before = GC.GetAllocatedBytesForCurrentThread( );
        for ( var index = 0; index < Steps; index++ )
        {
            GC.KeepAlive( new TouchTap( 0, 2, 1, new( "canvas" ), new( 400, 300 ) ) );
        }

        var budget = GC.GetAllocatedBytesForCurrentThread( ) - before;
        Assert.True( actual <= budget, $"Tap records allocated {actual} bytes; budget {budget}" );
        Assert.Equal( Steps, sink.Taps );
    }

    private static TouchFrame Frame( int id, TouchPhase phase ) => new( 0, 1, 0,
        [new( id, 42, Position( id ), phase, 0, 0 )], Modifiers.None, false );

    private static Point2 Position( int id ) => id switch
    {
        1 => new( 300, 300 ),
        2 => new( 500, 300 ),
        _ => new( 400, 300 )
    };

    private sealed class Sink : ITouchRecognitionSink
    {
        public bool CanLongPress => true;

        public void LongPress( long timestamp, Point2 point, Modifiers mods ) => throw new InvalidOperationException( "No eligible hold." );

        public SurfaceId Owner => new( "canvas" );

        internal TouchTap? Last { get; private set; }

        internal int Taps { get; private set; }

        internal int Views { get; private set; }

        internal ViewGestureEvent? LastView { get; private set; }

        public TouchPressPolicy Classify( Point2 point, Modifiers mods ) => TouchPressPolicy.Provisional;

        public bool OwnsPress( Point2 point, Modifiers mods ) => true;

        public void Pointer( TouchPointerEvents events )
        {
        }

        public void RetractPress( )
        {
        }

        public void View( ViewGestureEvent input )
        {
            LastView = input;
            Views++;
        }

        public void Tap( TouchTap input )
        {
            Last = input;
            Taps++;
        }
    }
}
