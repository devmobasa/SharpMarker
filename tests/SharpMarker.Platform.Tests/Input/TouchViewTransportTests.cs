using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class TouchViewTransportTests
{
    private const float PageEdgeLogicalX = 280;

    [Theory]
    [InlineData( false, false, false )]
    [InlineData( false, false, true )]
    [InlineData( false, true, false )]
    [InlineData( false, true, true )]
    [InlineData( true, false, false )]
    [InlineData( true, false, true )]
    [InlineData( true, true, false )]
    [InlineData( true, true, true )]
    public void RejectedForeignPressInterruptsTapBeforeTheBatchedFinalLiftAndDeferredHandoff( bool mouse, bool keepsToolbar, bool gestures )
    {
        var time = new ManualTimeProvider( );
        var app = BoardController( time, gestures );
        using var client = new TouchFrameClient( input => app.Handle( input ), time );
        client.Seat.KeepsToolbar = keepsToolbar;
        client.Server.EnterPointer( 50, 80, "A" );
        client.Server.LeftButton( true );
        client.Server.MovePointer( 80, 100 );
        client.Server.LeftButton( false );
        client.Roundtrip( );
        Assert.Single( app.State.Scene.Shapes );

        client.Server.TouchDown( 1, 100, 120, "A" );
        client.Server.TouchDown( 2, 200, 120, "A" );
        client.Roundtrip( );
        time.Advance( TimeSpan.FromMilliseconds( 150 ) );
        client.Server.TouchUp( 1 );
        client.Roundtrip( );
        var history = app.State.Session.Histories[app.State.Scene.Id];
        var shapes = app.State.Scene.Shapes;
        Assert.Equal( gestures ? 1 : 2, shapes.Length );

        // No handoff or dispatch occurs between the rejected press and the final lift.
        time.Advance( TimeSpan.FromMilliseconds( 10 ) );
        if ( mouse )
        {
            client.Server.EnterPointer( 100, 120, "B" );
            client.Server.LeftButton( true );
        }
        else
        {
            client.Server.TouchDown( 3, 100, 120, "B", frame: false );
        }

        client.Server.TouchUp( 2, frame: false );
        client.Server.TouchFrame( );
        client.Roundtrip( );

        Assert.Same( history, app.State.Session.Histories[app.State.Scene.Id] );
        Assert.Equal( shapes, app.State.Scene.Shapes );
        Assert.False( app.HasGesture );
        Assert.False( app.Router.ButtonsHeld );
        Assert.Equal( mouse || keepsToolbar ? 1 : 0, client.PlacementRequests );
        var pending = client.Seat.TakePressedElsewhere( );
        Assert.NotNull( pending );
        Assert.Same( client.Other.Surface, pending.Value.Surface );
        Assert.True( pending.Value.Touched );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void MousePressBetweenTouchLiftsCancelsTheTapAndPreservesTheMouseStroke( bool finishesBeforeLastLift )
    {
        var time = new ManualTimeProvider( );
        var app = BoardController( time );
        using var client = new TouchFrameClient( input => app.Handle( input ), time );
        client.Server.EnterPointer( 50, 80, "A" );
        client.Server.LeftButton( true );
        client.Server.MovePointer( 80, 100 );
        client.Server.LeftButton( false );
        client.Roundtrip( );
        var original = Assert.Single( app.State.Scene.Shapes );
        var undoCount = app.State.Session.Histories[app.State.Scene.Id].Undo.Length;

        client.Server.TouchDown( 1, 100, 120, "A" );
        client.Server.TouchDown( 2, 200, 120, "A" );
        client.Roundtrip( );
        time.Advance( TimeSpan.FromMilliseconds( 150 ) );
        client.Server.TouchUp( 1 );
        client.Roundtrip( );
        time.Advance( TimeSpan.FromMilliseconds( 10 ) );
        client.Server.MovePointer( 100, 170 );
        client.Server.LeftButton( true );
        client.Roundtrip( );
        Assert.True( app.State.HasPreview );
        if ( finishesBeforeLastLift )
        {
            client.Server.MovePointer( 150, 200 );
            client.Server.LeftButton( false );
            client.Roundtrip( );
        }

        var history = app.State.Session.Histories[app.State.Scene.Id];
        time.Advance( TimeSpan.FromMilliseconds( 10 ) );
        client.Server.TouchUp( 2 );
        client.Roundtrip( );
        Assert.Same( history, app.State.Session.Histories[app.State.Scene.Id] );
        Assert.Equal( !finishesBeforeLastLift, app.State.HasPreview );
        if ( !finishesBeforeLastLift )
        {
            client.Server.MovePointer( 150, 200 );
            client.Server.LeftButton( false );
            client.Roundtrip( );
        }

        Assert.Equal( 2, app.State.Scene.Shapes.Length );
        Assert.Equal( original, app.State.Scene.Shapes[0] );
        Assert.Equal( undoCount + 1, app.State.Session.Histories[app.State.Scene.Id].Undo.Length );
        Assert.Empty( app.State.Session.Histories[app.State.Scene.Id].Redo );
        Assert.False( app.HasGesture );
    }

    [Fact]
    public void TwoFingerTapThroughWaylandUndoesAStrokeWithoutAddingADot( )
    {
        var time = new ManualTimeProvider( );
        var app = BoardController( time );
        using var client = new TouchFrameClient( input => app.Handle( input ), time );
        client.Server.TouchDown( 1, 100, 120, "A" );
        client.Server.TouchMotion( 1, 150, 160 );
        client.Server.TouchUp( 1 );
        client.Roundtrip( );
        Assert.Single( app.State.Scene.Shapes );

        client.Server.TouchDown( 2, 100, 120, "A", frame: false );
        client.Server.TouchDown( 3, 200, 120, "A", frame: false );
        client.Server.TouchFrame( );
        client.Server.TouchUp( 2 );
        client.Roundtrip( );
        Assert.Single( app.State.Scene.Shapes );
        client.Server.TouchUp( 3 );
        client.Roundtrip( );

        Assert.Empty( app.State.Scene.Shapes );
        Assert.False( app.State.HasPreview );
        Assert.False( app.Router.ButtonsHeld );
        Assert.False( app.IsViewGestureActive );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFreshOwnerAfterAnIgnoredFingerMustPassMonitorAdmissionWithGesturesOff( bool keepsToolbar )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false } };
        var time = new ManualTimeProvider( );
        var app = new InteractionController( config, time, new TestTextLayout( ), new( 400, 240 ) );
        using var client = new TouchFrameClient( input => app.Handle( input ), time );
        client.Seat.KeepsToolbar = keepsToolbar;
        client.Server.TouchDown( 1, 100, 120, "A" );
        client.Server.TouchDown( 2, 200, 120, "A" );
        client.Server.TouchMotion( 1, 130, 140 );
        client.Server.TouchUp( 1 );
        client.Roundtrip( );
        Assert.Single( app.State.Scene.Shapes );
        Assert.Equal( 0, client.PlacementRequests );

        client.Server.TouchDown( 3, 100, 120, "B" );
        client.Server.TouchMotion( 3, 150, 160 );
        client.Roundtrip( );
        Assert.False( app.State.HasPreview );
        Assert.False( app.Router.ButtonsHeld );
        Assert.Equal( keepsToolbar ? 1 : 0, client.PlacementRequests );
        var refused = client.Seat.TakePressedElsewhere( );
        Assert.NotNull( refused );
        Assert.Same( client.Other.Surface, refused.Value.Surface );
        Assert.True( refused.Value.Touched );
        client.Server.TouchUp( 3 );
        client.Server.TouchUp( 2 );
        client.Roundtrip( );
        Assert.Single( app.State.Scene.Shapes );
        Assert.False( app.IsViewGestureActive );
    }

    [Fact]
    public void ThirdDownCompletesMotionFlushedBeforeItsNonBoundaryFrame( )
    {
        var time = new ManualTimeProvider( );
        var app = BoardController( time );
        using var client = new TouchFrameClient( input => app.Handle( input ), time );
        StartMovement( client );
        Assert.Equal( new Vector2( -20, 0 ), app.State.Viewport.Offset );
        client.Server.TouchMotion( 1, 130, 120, frame: false );
        client.Server.TouchMotion( 2, 230, 120, frame: false );
        client.Server.TouchDown( 3, 300, 120, "A", frame: false );
        client.Roundtrip( );

        Assert.Equal( new Vector2( -30, 0 ), app.State.Viewport.Offset );
        Assert.Equal( new Vector2( -30, 0 ), app.State.Session.PageOffsets[app.State.Scene.Id] );
        Assert.Empty( app.State.Scene.Shapes );
    }

    [Fact]
    public void PageEdgeTransportsEveryReleaseAndSpendsNewFingersUntilThePhysicalSequenceDrains( )
    {
        var time = new ManualTimeProvider( );
        var app = BoardController( time );
        var raw = new List<InputEvent>( );
        using var client = new TouchFrameClient( input =>
        {
            raw.Add( input );
            app.Handle( input );
        }, time );

        client.Seat.UsePlaces( _ => default( Vector2 ), ( _, _ ) => true, EdgeBefore );
        StartMovement( client );
        client.Server.TouchMotion( 1, 400, 120, frame: false );
        client.Server.TouchMotion( 2, 420, 120, frame: false );
        client.Server.TouchFrame( );
        client.Roundtrip( );
        Assert.Contains( raw, input => input is TouchCanceled { Reason: TouchCancelReason.PageEdge } );
        var view = app.State.Viewport;
        client.Server.TouchDown( 3, 100, 120, "A" );
        client.Server.TouchMotion( 3, 150, 150 );
        client.Server.TouchUp( 3 );
        client.Roundtrip( );
        Assert.Equal( view, app.State.Viewport );
        Assert.False( app.State.HasPreview );
        Assert.Empty( app.State.Scene.Shapes );
        client.Server.TouchUp( 1 );
        client.Server.TouchUp( 2 );
        client.Roundtrip( );
        Assert.Equal( [3, 1, 2], ReleasedContacts( raw ) );
        client.Server.TouchDown( 4, 100, 120, "A" );
        client.Server.TouchMotion( 4, 150, 150 );
        client.Server.TouchUp( 4 );
        client.Roundtrip( );
        Assert.Single( app.State.Scene.Shapes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void RemovingTheOwningMonitorEndsRecognitionAndKeepsAnAlreadySettledBoard( bool settled )
    {
        var time = new ManualTimeProvider( );
        var app = BoardController( time );
        using var client = new TouchFrameClient( input => app.Handle( input ), time );
        StartMovement( client );
        if ( settled )
        {
            client.Server.TouchUp( 1 );
            client.Roundtrip( );
        }

        client.Server.RemoveGlobal( 110 );
        client.Roundtrip( );
        Assert.Equal( SharpMarker.Platform.Wayland.OverlayExitReason.OutputRemoved, client.Surface.CloseReason );
        app.ResizeViewport( new( 400, 240 ), new( 400, 0 ) );
        client.Seat.Activate( client.Other, preserveTouchSequence: !client.Surface.Closed );
        var view = app.State.Viewport;
        Assert.False( app.IsViewGestureActive );
        Assert.Equal( new Vector2( -20, 0 ), view.Offset );
        client.Server.TouchMotion( 2, 250, 120 );
        client.Server.TouchUp( 2 );
        client.Roundtrip( );
        Assert.Equal( view, app.State.Viewport );
        Assert.Empty( app.State.Scene.Shapes );
    }

    [Fact]
    public void TwoPhysicalFingersPinchThroughBatchedWaylandFramesAndChangeTheView( )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false } };
        var time = new ManualTimeProvider( );
        var app = new InteractionController( TouchTestConfig.WithOptions( config, new( true ) ), time, new TestTextLayout( ), new( 400, 240 ) );
        app.Execute( CommandNames.ToggleWhiteboard );
        using var client = new TouchFrameClient( input => app.Handle( input ), time );
        client.Server.TouchDown( 1, 100, 120, "A", frame: false );
        client.Server.TouchDown( 2, 200, 120, "A", frame: false );
        client.Server.TouchFrame( );
        client.Roundtrip( );
        client.Server.TouchMotion( 1, 80, 120, frame: false );
        client.Server.TouchMotion( 2, 220, 120, frame: false );
        client.Server.TouchFrame( );
        client.Roundtrip( );

        Assert.Equal( 1.4f, app.State.Viewport.Zoom, 5 );
        Assert.False( app.State.HasPreview );
        Assert.Empty( app.State.Scene.Shapes );
        Assert.False( app.Router.ButtonsHeld );
        client.Server.TouchUp( 1, frame: false );
        client.Server.TouchUp( 2, frame: false );
        client.Server.TouchFrame( );
        client.Roundtrip( );
        Assert.False( app.IsViewGestureActive );
    }

    private static InteractionController BoardController( TimeProvider time, bool gestures = true )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false } };
        var app = new InteractionController( TouchTestConfig.WithOptions( config, new( gestures ) ), time, new TestTextLayout( ), new( 400, 240 ) );
        app.Execute( CommandNames.ToggleWhiteboard );

        return app;
    }

    private static void StartMovement( TouchFrameClient client )
    {
        client.Server.TouchDown( 1, 100, 120, "A", frame: false );
        client.Server.TouchDown( 2, 200, 120, "A", frame: false );
        client.Server.TouchFrame( );
        client.Server.TouchMotion( 1, 120, 120, frame: false );
        client.Server.TouchMotion( 2, 220, 120, frame: false );
        client.Server.TouchFrame( );
        client.Roundtrip( );
    }

    private static Point2? EdgeBefore( Point2 from, Point2 to ) => to.X >= PageEdgeLogicalX ? new( PageEdgeLogicalX - 1, from.Y ) : null;

    private static IEnumerable<int> ReleasedContacts( IEnumerable<InputEvent> input ) => input
        .OfType<TouchFrame>( )
        .SelectMany( frame => frame.Changes )
        .Where( sample => sample.Phase == TouchPhase.Up )
        .Select( sample => sample.ContactId );
}
