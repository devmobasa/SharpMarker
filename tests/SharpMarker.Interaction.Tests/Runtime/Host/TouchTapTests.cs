using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchTapTests
{
    [Theory]
    [InlineData( 8, true )]
    [InlineData( 9, false )]
    public void CoalescedExcursionCancelsATapEvenWhenTheSamplePositionReturned( float excursion, bool undoes )
    {
        var touch = WithStroke( );
        touch.Join( );
        touch.MoveOne( 2, 500, 300, excursion );
        touch.Up( 1, 300 );
        touch.Up( 2, 500 );

        Assert.Equal( undoes ? 0 : 1, touch.Scenario.Scene.Shapes.Length );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TapAfterAPendingPinchEndsItsLeaseBeforeUndoAndPreservesBorrowedCapture( bool borrowed )
    {
        var touch = new TouchViewDriver( false );
        touch.Scenario.Press( 100, 100 ).Move( 160, 140 ).Release( );
        if ( borrowed )
        {
            touch.Scenario.Command( CommandNames.ToggleFreeze );
        }

        touch.Join( );
        touch.Move( 280, 520 );
        var capture = Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
        touch.Up( 1, 280 );
        touch.Up( 2, 520 );
        Assert.True( touch.App.State.Freeze.Capturing );
        Assert.True( touch.App.State.Freeze.HeldByTouch );
        Assert.True( touch.App.IsViewGestureActive );
        touch.Join( );
        touch.Up( 1, 300 );
        Assert.Single( touch.Scenario.Scene.Shapes );
        touch.Up( 2, 500 );

        Assert.Empty( touch.Scenario.Scene.Shapes );
        Assert.Equal( 0, touch.Scenario.UndoCount );
        Assert.Single( touch.Scenario.Session.Histories[touch.Scenario.Scene.Id].Redo );
        Assert.False( touch.App.HasGesture );
        Assert.False( touch.App.IsViewGestureActive );
        Assert.False( touch.App.State.Freeze.HeldByTouch );
        Assert.Equal( borrowed, touch.App.State.Freeze.Capturing );
        Assert.Equal( borrowed, touch.App.State.Freeze.HeldByUser );
        Assert.Equal( !borrowed, touch.Scenario.Effects.Any( effect => effect is CancelOperation cancel && cancel.Operation == capture.Operation ) );

        var pixels = new FrozenBackground( new( new string( 'a', 64 ) ), true );
        touch.Scenario.Complete( capture, new FrozenCaptured( touch.Scenario.Scene.Id, pixels, new byte[] { 1 } ) );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        Assert.Equal( borrowed ? pixels : null, touch.App.State.Viewport.Frozen );
        Assert.False( touch.App.State.Freeze.Capturing );
        Assert.False( touch.App.State.Freeze.HeldByTouch );
        Assert.False( touch.App.IsViewGestureActive );
        Assert.Single( touch.Scenario.Effects.OfType<CaptureBackground>( ) );
    }

    [Theory]
    [InlineData( 119, true )]
    [InlineData( 120, false )]
    public void OneFingerViewModeRequiresTheOriginalJoinWindowForTapUndo( int joinMs, bool undoes )
    {
        var touch = WithStroke( new( true, OneFingerMovesView: true ) );
        touch.Down( 1, 300 );
        touch.Scenario.Wait( joinMs );
        touch.Down( 2, 500 );
        touch.Scenario.Wait( 10 );
        touch.Up( 1, 300 );
        touch.Scenario.Wait( 10 );
        touch.Up( 2, 500 );

        Assert.Equal( undoes ? 0 : 1, touch.Scenario.Scene.Shapes.Length );
        Assert.False( touch.App.HasGesture );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RoutedTapCannotCancelAnUnrelatedCanvasGestureOrChromeCapture( bool chrome )
    {
        var scenario = Scenario.Start( Scenario.StillToolbar( ), touch: new( true ) );
        scenario.Press( 300, 400 ).Move( 360, 440 ).Release( );
        var point = new Point2( 400, 400 );
        if ( chrome )
        {
            point = scenario.App
                .Build( )
                .First( node => node.Key.Owner == "toolbar:tool.line" ).Bounds.Center;
        }

        scenario.Press( point.X, point.Y );
        var captured = scenario.App.Router.Captured;
        Assert.NotNull( captured );
        var session = scenario.Session;
        scenario.Send( new TouchTap( 0, 2, 1, new( "canvas" ), new( 400, 300 ) ) );

        Assert.Equal( captured, scenario.App.Router.Captured );
        Assert.Same( session, scenario.Session );
        Assert.True( scenario.App.Router.ButtonsHeld );
        scenario.Release( );
    }

    [Theory]
    [InlineData( 250, 80, 8, 1, true )]
    [InlineData( 251, 80, 8, 1, false )]
    [InlineData( 250, 81, 8, 1, false )]
    [InlineData( 250, 80, 9, 1, false )]
    [InlineData( 250, 80, 8, 2, true )]
    [InlineData( 251, 80, 8, 2, false )]
    [InlineData( 250, 81, 8, 2, false )]
    [InlineData( 250, 80, 9, 2, false )]
    public void DurationSpreadAndGreatestExcursionDecideUndoOnTheLastLift( int duration, int spread, int excursion, int movingFinger, bool undoes )
    {
        var touch = WithStroke( );
        touch.Join( );
        var down = movingFinger == 1 ? 300 : 500;
        touch.MoveOne( movingFinger, down + excursion, 300, excursion );
        touch.MoveOne( movingFinger, down, 300, 0 );
        touch.Scenario.Wait( duration - spread );
        touch.Up( 2, 500 );
        Assert.Single( touch.Scenario.Scene.Shapes );
        Assert.False( touch.App.HasGesture );
        touch.Scenario.Wait( spread );
        touch.Up( 1, 300 );

        Assert.Equal( undoes ? 0 : 1, touch.Scenario.Scene.Shapes.Length );
        Assert.False( touch.App.State.HasPreview );
        Assert.Null( touch.App.Router.Captured );
        touch.Up( 1, 300 );
        Assert.Equal( undoes ? 0 : 1, touch.Scenario.Scene.Shapes.Length );
    }

    [Fact]
    public void EmptyHistoryUsesTheExistingCommandRefusalWithoutLeavingADot( )
    {
        var touch = new TouchViewDriver( );
        var refusal = touch.App.Availability( CommandNames.Undo ).Text;
        touch.Join( );
        touch.Up( 1, 300 );
        touch.Up( 2, 500 );

        Assert.Empty( touch.Scenario.Scene.Shapes );
        Assert.Equal( "Nothing to undo", touch.App.State.Notices.Text );
        Assert.Equal( refusal, touch.App.State.Notices.Text );
        Assert.False( touch.App.HasGesture );
    }

    [Theory]
    [InlineData( "cancel" )]
    [InlineData( "escape" )]
    [InlineData( "command" )]
    [InlineData( "view-cancel" )]
    [InlineData( "release-motion" )]
    [InlineData( "release-command" )]
    [InlineData( "release-escape" )]
    public void CanceledCandidatesAndViewsNeverTap( string ending )
    {
        var touch = WithStroke( );
        touch.Join( );
        switch ( ending )
        {
            case "view-cancel":
                touch.Move( 280, 520 );
                touch.Move( 300, 500 );
                touch.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );

                break;
            case "cancel":
                touch.Scenario.Send( new TouchCanceled( 0, 1, TouchCancelReason.Compositor, true ) );

                break;
            case "escape":
                touch.Scenario.Key( TestKeys.Escape );

                break;
            case "release-motion":
                touch.Up( 1, 300 );
                touch.MoveOne( 2, 509, 300, 9 );
                touch.MoveOne( 2, 500, 300, 0 );

                break;
            case "release-command":
                touch.Up( 1, 300 );
                touch.Scenario.Command( CommandNames.ResetZoom );

                break;
            case "release-escape":
                touch.Up( 1, 300 );
                touch.Scenario.Key( TestKeys.Escape );

                break;
            default:
                touch.Scenario.Command( CommandNames.ResetZoom );

                break;
        }

        touch.Up( 1, 300 );
        touch.Up( 2, 500 );
        Assert.Single( touch.Scenario.Scene.Shapes );
        Assert.False( touch.App.HasGesture );
    }

    [Fact]
    public void ExpiredStationaryCandidateCanStillStartAPinch( )
    {
        var touch = WithStroke( );
        touch.Join( );
        touch.Scenario.Advance( 251 );
        touch.Move( 280, 520 );
        Assert.Equal( 1.2f, touch.App.State.Viewport.Zoom, 5 );
        touch.Up( 1, 280 );
        touch.Up( 2, 520 );
        Assert.Single( touch.Scenario.Scene.Shapes );
    }

    [Fact]
    public void ThirdFingerWithRedoOffSpendsTheCandidateUntilEveryFingerLifts( )
    {
        var touch = WithStroke( );
        var view = touch.App.State.Viewport;
        touch.Join( );
        touch.Down( 3, 600 );
        touch.Up( 3, 600 );
        touch.Move( 320, 520 );
        Assert.Equal( view, touch.App.State.Viewport );
        Assert.False( touch.App.IsViewGestureActive );
        touch.Up( 1, 320 );
        touch.Up( 2, 520 );

        Assert.Single( touch.Scenario.Scene.Shapes );
        Assert.False( touch.App.State.HasPreview );
    }

    [Theory]
    [InlineData( false, false, false )]
    [InlineData( true, false, true )]
    [InlineData( true, true, false )]
    public void ThirdFingerOptionAndFourthFingerDecideRedo( bool redo, bool fourth, bool redoes )
    {
        var touch = WithStroke( new( true, ThreeFingerTapRedo: redo ) );
        touch.Scenario.Command( CommandNames.Undo );
        touch.Join( );
        touch.Down( 3, 600 );
        if ( fourth )
        {
            touch.Down( 4, 650 );
            touch.Up( 4, 650 );
        }

        touch.Up( 2, 500 );
        touch.Up( 1, 300 );
        Assert.Empty( touch.Scenario.Scene.Shapes );
        touch.Up( 3, 600 );
        Assert.Equal( redoes ? 1 : 0, touch.Scenario.Scene.Shapes.Length );
        Assert.False( touch.App.HasGesture );
    }

    [Theory]
    [InlineData( 250, 80, 8, true )]
    [InlineData( 251, 80, 8, false )]
    [InlineData( 250, 81, 8, false )]
    [InlineData( 250, 80, 9, false )]
    public void ThirdFingerUsesTheSameDurationSpreadAndExcursionLimits( int duration, int spread, int excursion, bool redoes )
    {
        var touch = WithStroke( new( true, ThreeFingerTapRedo: true ) );
        touch.Scenario.Command( CommandNames.Undo );
        touch.Join( );
        touch.Down( 3, 600 );
        touch.MoveOne( 3, 600 + excursion, 300, excursion );
        touch.MoveOne( 3, 600, 300, 0 );
        touch.Scenario.Wait( duration - spread );
        touch.Up( 1, 300 );
        touch.Up( 2, 500 );
        touch.Scenario.Wait( spread );
        touch.Up( 3, 600 );

        Assert.Equal( redoes ? 1 : 0, touch.Scenario.Scene.Shapes.Length );
        Assert.False( touch.App.HasGesture );
    }

    [Theory]
    [InlineData( "surface" )]
    [InlineData( "late" )]
    [InlineData( "moved" )]
    [InlineData( "releasing" )]
    public void ThirdFingerMustJoinAnEligibleCandidateOnItsOwnSurface( string invalid )
    {
        var touch = WithStroke( new( true, ThreeFingerTapRedo: true ) );
        touch.Scenario.Command( CommandNames.Undo );
        touch.Join( );
        if ( invalid == "late" )
        {
            touch.Scenario.Wait( 251 );
        }
        else if ( invalid == "moved" )
        {
            touch.MoveOne( 1, 309, 300, 9 );
        }
        else if ( invalid == "releasing" )
        {
            touch.Up( 1, 300 );
        }

        touch.Down( 3, 600, surface: invalid == "surface" ? 84 : 42 );
        touch.Up( 1, 300 );
        touch.Up( 2, 500 );
        touch.Up( 3, 600 );
        Assert.Empty( touch.Scenario.Scene.Shapes );
        Assert.False( touch.App.HasGesture );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TapUndoOptionAndExcludedEyedropperKeepThePreviousStroke( bool excluded )
    {
        var touch = WithStroke( new( true, TwoFingerTapUndo: excluded ) );
        if ( excluded )
        {
            touch.App.OpenColorPicker( );
            touch.App.BeginEyedropper( );
        }

        touch.Join( );
        touch.Up( 1, 300 );
        touch.Up( 2, 500 );
        Assert.Single( touch.Scenario.Scene.Shapes );
    }

    private static TouchViewDriver WithStroke( TouchRuntimeOptions? options = null )
    {
        var touch = new TouchViewDriver( options: options );
        touch.Scenario.Press( 100, 100 ).Move( 160, 140 ).Release( );
        Assert.Single( touch.Scenario.Scene.Shapes );

        return touch;
    }
}
