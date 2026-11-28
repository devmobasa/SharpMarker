using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Adjacent to the router matrix: raw transport stops in Host; surfaces see only the ordinary pointer families.</summary>
public sealed class RawTouchRoutingTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RejectedPressNeverRoutesOrDisturbsAnOrdinaryPointerCapture( bool gestures )
    {
        var s = Scenario.StartCanvas( touch: new( gestures ) );
        var observed = new ProbeSurface( );
        s.App.State.Surfaces.Push( observed );
        s.Press( 300, 300 );
        var captured = s.App.Router.Captured;
        Assert.NotNull( captured );
        Assert.NotEmpty( observed.Inputs );
        observed.Inputs.Clear( );

        var session = s.Session;
        s.Send( new PointerPressRejected( 0 ) );
        Assert.Empty( observed.Inputs );
        Assert.Equal( captured, s.App.Router.Captured );
        Assert.True( s.App.Router.ButtonsHeld );
        Assert.Same( session, s.Session );
        s.Release( );
        Assert.Contains( observed.Inputs, input => input is PointerButton { Pressed: false } );
    }

    [Fact]
    public void RawFramesAndCancellationNeverBroadcastButTheirPointerEventsDo( )
    {
        var s = Scenario.StartCanvas( );
        var observed = new ProbeSurface( );
        s.App.State.Surfaces.Push( observed );
        var frame = new TouchFrame( 10, 1, 0, [new( 1, 42, new( 300, 300 ), TouchPhase.Down, 10, 0 )], Modifiers.None, false );
        s.Send( frame );
        s.Send( new TouchFrame( 11, 1, 0, [], Modifiers.None, true ) );
        s.Send( new TouchCanceled( 12, 1, TouchCancelReason.Compositor, true ) );

        Assert.DoesNotContain( observed.Inputs, input => input is TouchFrame or TouchCanceled );
        Assert.Contains( observed.Inputs, input => input is PointerMoved { Origin: PointerOrigin.Touch } );
        Assert.Contains( observed.Inputs, input => input is PointerButton { Pressed: true, Origin: PointerOrigin.Touch } );
        Assert.Contains( observed.Inputs, input => input is InteractionCanceled );
        Assert.Null( s.App.Router.Captured );
    }

    [Fact]
    public void TouchCountsTheSameActionsAndShowsTheSameHudAsPointerInput( )
    {
        var config = new AppConfig { InputHud = new( ) { Enabled = true, ShowMouse = true } };
        var touch = new InteractionRuntime( config, new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ) );
        var pointer = new InteractionRuntime( config, new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ) );
        touch.Handle( new TouchFrame( 1, 1, 0, [new( 1, 42, new( 300, 300 ), TouchPhase.Down, 1, 0 )], Modifiers.None, false ) );
        touch.Handle( new TouchFrame( 2, 1, 0, [new( 1, 42, new( 320, 320 ), TouchPhase.Motion, 2, 28 )], Modifiers.None, true ) );
        touch.Handle( new TouchFrame( 3, 1, 0, [new( 1, 42, new( 320, 320 ), TouchPhase.Up, 3, 28 )], Modifiers.None, false ) );
        pointer.Handle( new PointerMoved( 1, new( 300, 300 ), PointerButtons.None, Modifiers.None ) );
        pointer.Handle( new PointerButton( 1, new( 300, 300 ), MouseButton.Left, true, Modifiers.None ) );
        pointer.Handle( new PointerMoved( 2, new( 320, 320 ), PointerButtons.Left, Modifiers.None ) );
        pointer.Handle( new PointerButton( 3, new( 320, 320 ), MouseButton.Left, false, Modifiers.None ) );

        Assert.Equal( 2, touch.Actions );
        Assert.NotEmpty( touch.InputHud.Shown( config.InputHud, touch.UiText.Hud ) );
        Assert.Equal( pointer.State.Presses, touch.State.Presses );
        Assert.Equal( pointer.Actions, touch.Actions );
        Assert.Equal( pointer.InputHud.Shown( config.InputHud, pointer.UiText.Hud ), touch.InputHud.Shown( config.InputHud, touch.UiText.Hud ) );
    }

    [Fact]
    public void HidingMidTouchAllowsANewSeatSequenceOnTheSameController( )
    {
        var s = Scenario.StartCanvas( );
        s.Send( new TouchFrame( 1, 1, 0, [new( 1, 42, new( 300, 300 ), TouchPhase.Down, 1, 0 )], Modifiers.None, false ) );
        s.Send( new TouchFrame( 2, 1, 0, [new( 1, 42, new( 320, 320 ), TouchPhase.Motion, 2, 28 )], Modifiers.None, true ) );
        Assert.True( s.App.State.HasPreview );
        s.App.Suspend( );
        Assert.False( s.App.State.HasPreview );
        Assert.Empty( s.Scene.Shapes );

        // A replacement seat starts its own sequence counter again, and need not reuse the previous physical contact id.
        s.Send( new TouchFrame( 3, 1, 0, [new( 2, 84, new( 300, 300 ), TouchPhase.Down, 3, 0 )], Modifiers.None, false ) );
        s.Send( new TouchFrame( 4, 1, 0, [new( 2, 84, new( 350, 350 ), TouchPhase.Motion, 4, 70 )], Modifiers.None, true ) );
        s.Send( new TouchFrame( 5, 1, 0, [new( 2, 84, new( 350, 350 ), TouchPhase.Up, 5, 70 )], Modifiers.None, false ) );

        Assert.Single( s.Scene.Shapes );
        Assert.Null( s.App.Router.Captured );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SecondaryTransitionsAndMouseFramesNeverFlushOwnerMotion( bool ownerLiftsBeforeBoundary )
    {
        var s = Scenario.StartCanvas( );
        var observed = new ProbeSurface( );
        s.App.State.Surfaces.Push( observed );
        s.Send( new TouchFrame( 10, 1, 0, [new( 1, 42, new( 300, 300 ), TouchPhase.Down, 10, 0 )], Modifiers.None, false ) );
        var expected = new List<InputEvent>
        {
            new PointerMoved( 10, new( 300, 300 ), PointerButtons.None, Modifiers.None ) { Origin = PointerOrigin.Touch },
            new PointerButton( 10, new( 300, 300 ), MouseButton.Left, true, Modifiers.None ) { Origin = PointerOrigin.Touch }
        };

        s.Send( new TouchFrame( 20, 1, 0, [new( 1, 42, new( 340, 320 ), TouchPhase.Motion, 20, 45 )], Modifiers.None, false ) );
        s.Send( new TouchFrame( 21, 1, 0, [new( 2, 42, new( 400, 300 ), TouchPhase.Down, 21, 0 )], Modifiers.None, false ) );
        s.Send( new PointerFrame( 22 ) );
        s.Send( new TouchFrame( 23, 1, 0, [new( 2, 42, new( 400, 300 ), TouchPhase.Up, 23, 0 )], Modifiers.None, false ) );
        Assert.Equal( expected, observed.Inputs.Where( IsPointerInput ) );

        var motionAt = ownerLiftsBeforeBoundary ? 24 : 25;
        expected.Add( new PointerMoved( motionAt, new( 340, 320 ), PointerButtons.Left, Modifiers.None ) { Origin = PointerOrigin.Touch } );
        if ( ownerLiftsBeforeBoundary )
        {
            s.Send( new TouchFrame( 24, 1, 0, [new( 1, 42, new( 340, 320 ), TouchPhase.Up, 24, 45 )], Modifiers.None, false ) );
            expected.Add( new PointerButton( 24, new( 340, 320 ), MouseButton.Left, false, Modifiers.None ) { Origin = PointerOrigin.Touch } );
            Assert.Equal( expected, observed.Inputs.Where( IsPointerInput ) );
        }

        s.Send( new TouchFrame( 25, 1, 0, [], Modifiers.None, true ) );
        Assert.Equal( expected, observed.Inputs.Where( IsPointerInput ) );
        if ( !ownerLiftsBeforeBoundary )
        {
            s.Send( new TouchFrame( 26, 1, 0, [new( 1, 42, new( 340, 320 ), TouchPhase.Up, 26, 45 )], Modifiers.None, false ) );
            expected.Add( new PointerButton( 26, new( 340, 320 ), MouseButton.Left, false, Modifiers.None ) { Origin = PointerOrigin.Touch } );
        }

        Assert.Equal( expected, observed.Inputs.Where( IsPointerInput ) );
    }

    private static bool IsPointerInput( InputEvent input ) => input is PointerMoved or PointerButton;

    private sealed class ProbeSurface : ISurface
    {
        public SurfaceId Id => new( "raw-touch-probe" );

        public SurfaceTraits Traits => SurfaceTraits.None;

        public bool WantsKeys => false;

        internal List<InputEvent> Inputs { get; } = [];

        public bool Contains( Point2 point ) => true;

        public Claim ClaimPointer( Point2 point, MouseButton? button ) => Claim.Capture;

        public Outcome Handle( InputEvent input )
        {
            Inputs.Add( input );

            return Outcome.Consumed;
        }

        public void Build( DisplayListBuilder builder, LayoutContext layout )
        {
        }

        public long? NextDeadline( long now ) => null;
    }
}
