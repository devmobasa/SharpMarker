using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchLongPressRecognitionTests
{
    [Theory]
    [InlineData( 499, false )]
    [InlineData( 500, true )]
    [InlineData( 900, true )]
    public void OnlyTheLiftAtOrAfterTheHoldThresholdRequestsTheMenu( int milliseconds, bool opens )
    {
        var hold = new Hold( );
        hold.Down( );
        hold.Advance( milliseconds );
        Assert.Empty( hold.Sink.Menus );
        Assert.Empty( hold.Sink.Events );

        hold.Change( TouchPhase.Up, 308 );
        Assert.Equal( opens ? 1 : 0, hold.Sink.Menus.Count );
        if ( opens )
        {
            Assert.Equal( new Point2( 308, 300 ), hold.Sink.Menus[0] );
            Assert.Empty( hold.Sink.Events );
            Assert.Null( hold.Recognizer.LongPressRing( hold.Time.Timestamp ) );
            Assert.Null( hold.Recognizer.Deadline );
        }
        else
        {
            Assert.Contains( hold.Sink.Events, input => input is PointerButton { Button: MouseButton.Left, Pressed: true } );
            Assert.Contains( hold.Sink.Events, input => input is PointerButton { Button: MouseButton.Left, Pressed: false } );
        }
    }

    [Theory]
    [InlineData( false, 199, null )]
    [InlineData( false, 200, 0f )]
    [InlineData( false, 350, 0.5f )]
    [InlineData( false, 500, 1f )]
    [InlineData( true, 200, null )]
    [InlineData( true, 499, null )]
    [InlineData( true, 500, 1f )]
    public void TheClockDrivesTheRingAndReducedMotionWaitsForAFullRing( bool reduced, int milliseconds, float? progress )
    {
        var hold = new Hold( reduced: reduced );
        hold.Down( );
        Assert.Equal( reduced ? 500 : 200, hold.Recognizer.Deadline - hold.Time.Timestamp );
        hold.Advance( milliseconds );

        Assert.Equal( progress, hold.Recognizer.LongPressRing( hold.Time.Timestamp )?.Progress );
        Assert.Empty( hold.Sink.Menus );
        if ( milliseconds >= 500 )
        {
            Assert.Null( hold.Recognizer.Deadline );
        }
    }

    [Theory]
    [InlineData( 199, 8, true )]
    [InlineData( 199, 9, false )]
    [InlineData( 350, 8, true )]
    [InlineData( 350, 9, false )]
    [InlineData( 500, 8, true )]
    [InlineData( 500, 9, false )]
    public void GreatestExcursionPermanentlyDecidesSlopEvenAfterReturning( int milliseconds, float excursion, bool opens )
    {
        var hold = new Hold( );
        hold.Down( );
        hold.Advance( milliseconds );
        hold.Change( TouchPhase.Motion, 300, excursion: excursion );
        hold.Advance( 500 - milliseconds );
        Assert.Equal( opens, hold.Recognizer.LongPressRing( hold.Time.Timestamp ) is not null );
        hold.Change( TouchPhase.Up, 300 );

        Assert.Equal( opens ? 1 : 0, hold.Sink.Menus.Count );
        Assert.Equal( !opens, hold.Sink.Events.Any( input => input is PointerButton { Pressed: true } ) );
    }

    [Theory]
    [InlineData( 119, false, true )]
    [InlineData( 120, false, false )]
    [InlineData( 500, false, false )]
    [InlineData( 500, true, true )]
    public void ASecondFingerCancelsTheHoldAndKeepsTheExistingJoinRules( int milliseconds, bool neverDraw, bool joins )
    {
        var hold = new Hold( neverDraw: neverDraw );
        hold.Down( );
        hold.Advance( milliseconds );
        hold.Change( TouchPhase.Down, 500, id: 2 );
        Assert.Null( hold.Recognizer.LongPressRing( hold.Time.Timestamp ) );
        hold.Change( TouchPhase.Motion, 540, id: 2 );
        Assert.Equal( joins, hold.Sink.Views.Any( input => input is ViewGestureStarted ) );
        hold.Change( TouchPhase.Up, 300 );
        hold.Change( TouchPhase.Up, 540, id: 2 );

        Assert.Empty( hold.Sink.Menus );
    }

    [Theory]
    [InlineData( ( int ) TouchPressPolicy.Provisional, false, true, false )]
    [InlineData( ( int ) TouchPressPolicy.Provisional, true, true, true )]
    [InlineData( ( int ) TouchPressPolicy.Deferred, false, true, true )]
    [InlineData( ( int ) TouchPressPolicy.Deferred, false, false, false )]
    [InlineData( ( int ) TouchPressPolicy.Ordinary, true, true, false )]
    public void PolicyAndSettingsGateTheHold( int policy, bool neverDraw, bool gestures, bool opens )
    {
        var hold = new Hold( ( TouchPressPolicy ) policy, neverDraw, gestures );
        hold.Down( );
        hold.Advance( 600 );
        hold.Change( TouchPhase.Up, 300 );

        Assert.Equal( opens ? 1 : 0, hold.Sink.Menus.Count );
    }

    [Theory]
    [InlineData( TouchCancelReason.Compositor )]
    [InlineData( TouchCancelReason.PenTakeover )]
    [InlineData( TouchCancelReason.SurfaceRetargeted )]
    [InlineData( TouchCancelReason.PageEdge )]
    [InlineData( TouchCancelReason.DeviceLost )]
    [InlineData( TouchCancelReason.SurfaceGone )]
    public void CancellationRetiresTheRingAndCannotOpenAMenuOnALateLift( TouchCancelReason reason )
    {
        var hold = new Hold( );
        hold.Down( );
        hold.Advance( 500 );
        hold.Recognizer.Cancel( new( hold.Time.Timestamp, 1, reason, true ) );
        hold.Change( TouchPhase.Up, 300 );

        Assert.Null( hold.Recognizer.LongPressRing( hold.Time.Timestamp ) );
        Assert.Null( hold.Recognizer.Deadline );
        Assert.Empty( hold.Sink.Menus );
        Assert.Empty( hold.Sink.Events );
    }

    private sealed class Hold
    {
        internal ManualTimeProvider Time { get; } = new( );

        internal Sink Sink { get; }

        internal TouchRecognizer Recognizer { get; }

        internal Hold( TouchPressPolicy policy = TouchPressPolicy.Deferred, bool neverDraw = false, bool gestures = true, bool reduced = false )
        {
            Sink = new( policy );
            Recognizer = new( new( Time ), Sink, new( gestures, OneFingerMovesView: neverDraw, ReducedMotion: reduced ) );
        }

        internal void Down( ) => Change( TouchPhase.Down, 300 );

        internal void Advance( int milliseconds )
        {
            Time.Advance( TimeSpan.FromMilliseconds( milliseconds ) );
            Recognizer.Tick( Time.Timestamp );
        }

        internal void Change( TouchPhase phase, float x, float excursion = 0, int id = 1 )
        {
            var now = Time.Timestamp;
            Recognizer.Translate( new( now, 1, 0, [new( id, 42, new( x, 300 ), phase, now, excursion )], Modifiers.None, true ) );
        }
    }

    private sealed class Sink( TouchPressPolicy policy ) : ITouchRecognitionSink
    {
        public SurfaceId Owner => new( "canvas" );

        public bool CanLongPress => true;

        internal List<InputEvent> Events { get; } = [];

        internal List<Point2> Menus { get; } = [];

        internal List<ViewGestureEvent> Views { get; } = [];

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

        public void RetractPress( )
        {
        }

        public void View( ViewGestureEvent input ) => Views.Add( input );

        public void Tap( TouchTap input )
        {
        }

        public void LongPress( long timestamp, Point2 point, Modifiers mods ) => Menus.Add( point );
    }
}
