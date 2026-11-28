using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchOneFingerMoveTests
{
    private static readonly TouchRuntimeOptions MoveOptions = new( true, OneFingerMovesView: true );

    [Fact]
    public void ZoomedPicturePagePansWithoutCapturingTheDesktopOrMovingThePage( )
    {
        var picture = new ImageBackground( new( new string( 'a', 64 ) ) ) { Frame = new( 0, 0, 800, 600 ) };
        var session = Session.Create( );
        session = session with
        {
            Document = session.Document with { Assets = session.Document.Assets.Add( picture.Asset, new( picture.Asset, "image/png", 800, 600, 10 ) ) }
        };

        session = session.WithPages( [session.Document.Active with { Background = picture }] );
        var touch = new TouchViewDriver( false, session: session, options: MoveOptions );
        Assert.NotNull( touch.App.State.Backdrop.Picture );
        touch.App.State.Viewport = touch.App.State.Viewport with { Zoom = 2, Pan = new( -200, -100 ) };
        touch.Down( 1, 300 );
        touch.MoveOne( 1, 330, 320, 37 );
        touch.Up( 1, 330, 320 );

        Assert.Equal( new Vector2( -170, -80 ), touch.App.State.Viewport.Pan );
        Assert.Equal( 2, touch.App.State.Viewport.Zoom );
        Assert.Equal( default, touch.App.State.Viewport.Offset );
        Assert.Same( picture, touch.Scenario.Scene.Background );
        Assert.Empty( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        Assert.False( touch.App.IsViewGestureActive );
    }

    [Fact]
    public void FingerDragInTheTextEditorSelectsAndReplacesText( )
    {
        var touch = new TouchViewDriver( options: MoveOptions );
        touch.Scenario.Command( CommandNames.EnterTextMode ).Press( 200, 200 ).Release( ).Text( "abcd" );
        var view = touch.App.State.Viewport;
        touch.Down( 1, 210, 185 );
        touch.MoveOne( 1, 230, 185, 20 );
        touch.Up( 1, 230, 185 );
        touch.Scenario.Text( "X" );

        Assert.Equal( "aXd", touch.App.Router.TextInput!.Text );
        touch.Scenario.Key( TestKeys.Enter );
        Assert.Equal( "aXd", Assert.IsType<TextShape>( Assert.Single( touch.Scenario.Scene.Shapes ) ).Text );
        Assert.Equal( view, touch.App.State.Viewport );
        Assert.False( touch.App.IsViewGestureActive );
    }

    [Fact]
    public void FingerPressInTheEyedropperSamplesItsPointAndUpdatesThePicker( )
    {
        var touch = new TouchViewDriver( options: MoveOptions );
        touch.App.OpenColorPicker( );
        touch.App.BeginEyedropper( );
        var view = touch.App.State.Viewport;
        touch.Down( 1, 300 );
        touch.MoveOne( 1, 340, 300, 40 );
        touch.Up( 1, 340 );

        var sample = Assert.Single( touch.Scenario.Effects.OfType<SampleScreen>( ) );
        Assert.Equal( new Point2( 300, 300 ), sample.Point );
        var picked = new Rgba( 18, 52, 86 );
        touch.Scenario.Complete( sample, picked );
        var pickers = touch.App
            .Build( )
            .Select( node => node.Payload )
            .OfType<ColorPickerVisual>( );

        Assert.Equal( picked, Assert.Single( pickers ).Current );
        Assert.DoesNotContain( "eyedropper", touch.Scenario.Surfaces );
        Assert.Equal( view, touch.App.State.Viewport );
        Assert.False( touch.App.IsViewGestureActive );
        Assert.Empty( touch.Scenario.Scene.Shapes );
    }

    [Theory]
    [InlineData( Tool.Pen )]
    [InlineData( Tool.Select )]
    [InlineData( Tool.Text )]
    [InlineData( Tool.Callout )]
    [InlineData( Tool.Polygon )]
    public void CanvasPressesNeverReachAToolAndBoardMotionSettlesOnce( Tool tool )
    {
        var session = Session.Create( );
        session = session with { Tools = session.Tools with { CurrentTool = tool } };
        var touch = new TouchViewDriver( session: session, options: MoveOptions );
        var before = touch.App.State.Session;
        touch.Down( 1, 300 );
        touch.Scenario.Advance( 500 );
        touch.MoveOne( 1, 308, 300, 8 );
        Assert.False( touch.App.IsViewGestureActive );
        Assert.Same( before, touch.App.State.Session );
        touch.MoveOne( 1, 309, 300, 9 );
        Assert.True( touch.App.IsViewGestureActive );
        Assert.Equal( new Vector2( -9, 0 ), touch.App.State.Viewport.Offset );
        touch.MoveOne( 1, 340, 300, 40 );
        Assert.Same( before, touch.App.State.Session );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        touch.Up( 1, 340 );

        var settled = touch.App.State.Session;
        Assert.Equal( new Vector2( -40, 0 ), settled.PageOffsets[touch.Scenario.Scene.Id] );
        Assert.NotSame( before, settled );
        Assert.False( touch.App.IsViewGestureActive );
        Assert.False( touch.App.HasGesture );
        Assert.Equal( 0, touch.App.State.Presses );
        Assert.Empty( touch.Scenario.Scene.Shapes );
        Assert.DoesNotContain( "text", touch.Scenario.Surfaces );
        touch.Up( 1, 340 );
        Assert.Same( settled, touch.App.State.Session );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void DesktopMotionOnlyPansAnExistingZoom( float zoom )
    {
        var touch = new TouchViewDriver( false, options: MoveOptions );
        var view = touch.App.State.Viewport with { Zoom = zoom };
        if ( zoom > 1 )
        {
            view = view with { Pan = new( -200, -100 ), Frozen = new( new( new string( 'a', 64 ) ), true ) };
        }

        touch.App.State.Viewport = view;
        touch.Down( 1, 300 );
        touch.MoveOne( 1, 330, 320, 37 );
        touch.Up( 1, 330, 320 );
        Assert.Equal( zoom, touch.App.State.Viewport.Zoom );
        Assert.Equal( zoom == 1 ? default : new Vector2( -170, -80 ), touch.App.State.Viewport.Pan );
        Assert.Equal( default, touch.App.State.Viewport.Offset );
        Assert.Empty( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        Assert.Empty( touch.Scenario.Scene.Shapes );
    }

    [Fact]
    public void CanvasTapDoesNothingButTwoFingerTapStillUndoes( )
    {
        var touch = new TouchViewDriver( options: MoveOptions );
        touch.Scenario.Press( 100, 100 ).Move( 160, 140 ).Release( );
        var session = touch.App.State.Session;
        touch.Down( 1, 300 );
        touch.Up( 1, 300 );
        Assert.Same( session, touch.App.State.Session );
        Assert.Equal( 1, touch.App.State.Presses );
        touch.Join( );
        touch.Up( 1, 300 );
        touch.Up( 2, 500 );
        Assert.Empty( touch.Scenario.Scene.Shapes );
    }

    [Fact]
    public void OneFingerPanPreservesZoomInsideThePinchSnapBand( )
    {
        var touch = new TouchViewDriver( false, options: MoveOptions );
        touch.App.State.Viewport = touch.App.State.Viewport with { Zoom = 1.01f, Pan = new( -4, -3 ), Frozen = new( new( new string( 'a', 64 ) ), true ) };
        touch.Down( 1, 300 );
        touch.MoveOne( 1, 330, 320, 37 );
        touch.Up( 1, 330, 320 );

        Assert.Equal( 1.01f, touch.App.State.Viewport.Zoom );
        Assert.Equal( default, touch.App.State.Viewport.Pan );
    }

    [Fact]
    public void SecondFingerCanJoinALongMoveAndPinchFromTheCurrentView( )
    {
        var touch = new TouchViewDriver( options: MoveOptions );
        touch.Down( 1, 300 );
        touch.MoveOne( 1, 340, 300, 40 );
        touch.Scenario.Advance( 1000 );
        touch.Down( 2, 540 );
        var anchor = touch.App.State.Viewport.ToScene( new( 440, 300 ) );
        Assert.True( touch.App.IsViewGestureActive );
        touch.Move( 320, 560 );
        Assert.Equal( 1.2f, touch.App.State.Viewport.Zoom, 5 );
        Assert.Equal( new Point2( 440, 300 ), touch.App.State.Viewport.ToScreen( anchor ) );
        touch.Up( 1, 320 );
        touch.Up( 2, 560 );
        Assert.Empty( touch.Scenario.Scene.Shapes );
        Assert.Equal( 0, touch.App.State.Presses );
    }

    [Theory]
    [InlineData( "cancel" )]
    [InlineData( "escape" )]
    [InlineData( "command" )]
    public void MoveEndingsRevertOrSettleAndDrainTheFinger( string ending )
    {
        var touch = new TouchViewDriver( options: MoveOptions );
        var before = touch.App.State.Viewport;
        touch.Down( 1, 300 );
        touch.MoveOne( 1, 340, 300, 40 );
        if ( ending == "cancel" )
        {
            touch.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );
        }
        else if ( ending == "escape" )
        {
            touch.Scenario.Key( TestKeys.Escape );
        }
        else
        {
            touch.Scenario.Command( CommandNames.ToggleZoomLock );
        }

        var ended = touch.App.State.Viewport;
        Assert.Equal( ending == "command" ? new Vector2( -40, 0 ) : before.Offset, ended.Offset );
        Assert.False( touch.App.IsViewGestureActive );
        touch.MoveOne( 1, 360, 300, 60 );
        touch.Up( 1, 360 );
        Assert.Equal( ended, touch.App.State.Viewport );
        Assert.Empty( touch.Scenario.Scene.Shapes );
        Assert.DoesNotContain( touch.Scenario.Effects, effect => effect is Exit );
    }

    [Fact]
    public void ChromeTapStillClicksAButton( )
    {
        var scenario = Scenario.Start( Scenario.StillToolbar( ), touch: MoveOptions );
        var button = scenario.App
            .Build( )
            .First( node => node.Key.Owner == "toolbar:tool.line" );
        var point = button.Bounds.Center;
        scenario.Send( new TouchFrame( 0, 1, 0, [new( 1, 42, point, TouchPhase.Down, 0, 0 )], Modifiers.None, true ) );
        scenario.Send( new TouchFrame( 0, 1, 0, [new( 1, 42, point, TouchPhase.Up, 0, 0 )], Modifiers.None, true ) );

        Assert.Equal( Tool.Line, scenario.Session.Tools.CurrentTool );
        Assert.False( scenario.App.IsViewGestureActive );
    }

    [Fact]
    public void GesturesOffMakesAllNewOptionsInert( )
    {
        var touch = new TouchViewDriver( options: MoveOptions with { Gestures = false, ThreeFingerTapRedo = true } );
        touch.Join( );
        touch.Up( 1, 300 );
        touch.Up( 2, 500 );
        Assert.Single( touch.Scenario.Scene.Shapes );
        touch.Down( 1, 300 );
        touch.MoveOne( 1, 340, 300, 40 );
        touch.Up( 1, 340 );
        Assert.Equal( 2, touch.Scenario.Scene.Shapes.Length );
        Assert.Equal( default, touch.App.State.Viewport.Offset );
    }

    [Theory]
    [InlineData( "text" )]
    [InlineData( "eyedropper" )]
    public void ExcludedModesKeepTheirOrdinaryFingerPath( string mode )
    {
        var touch = new TouchViewDriver( options: MoveOptions );
        if ( mode == "text" )
        {
            touch.Scenario.Command( CommandNames.EnterTextMode ).Press( 100, 100 ).Release( ).Text( "note" );
            Assert.NotNull( touch.App.Router.TextInput );
        }
        else
        {
            touch.App.OpenColorPicker( );
            touch.App.BeginEyedropper( );
            Assert.Contains( "eyedropper", touch.Scenario.Surfaces );
        }

        var view = touch.App.State.Viewport;
        touch.Down( 1, 300 );
        touch.MoveOne( 1, 340, 300, 40 );
        touch.Up( 1, 340 );
        Assert.Equal( view, touch.App.State.Viewport );
        Assert.False( touch.App.IsViewGestureActive );
    }
}
