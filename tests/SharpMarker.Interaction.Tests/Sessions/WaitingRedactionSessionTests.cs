using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// A Blur or Pixelate over the live desktop waits for a capture before it is on the page. A save by command and a session file action that
/// start meanwhile take the session with that redaction in it, as Secure.
/// </summary>
public sealed class WaitingRedactionSessionTests
{
    private static readonly Rect2 Drawn = new( 200, 200, 320, 280 );

    public static TheoryData<SessionFileAction, RedactionMode> EveryAction( )
    {
        var rows = new TheoryData<SessionFileAction, RedactionMode>( );
        foreach ( var action in Enum.GetValues<SessionFileAction>( ) )
        {
            rows.Add( action, RedactionMode.Blur );
            rows.Add( action, RedactionMode.Pixelate );
        }

        return rows;
    }

    [Theory]
    [MemberData( nameof( EveryAction ) )]
    public void EveryActionTakesTheWaitingRedactionAsSecure( SessionFileAction action, RedactionMode mode )
    {
        var app = Start( );
        var capture = DrawWaiting( app, mode );

        var effects = app.Sessions.Request( action, "Lecture" ).Effects;

        var request = Assert.Single( effects.OfType<SessionFileRequest>( ) );
        AssertSecured( app, request.Snapshot );
        AssertSecured( app, app.State.Session );
        Assert.Contains( new CancelOperation( capture.Operation ), effects );
    }

    [Theory]
    [MemberData( nameof( EveryAction ) )]
    public void ACaptureThatArrivesAfterTheRequestChangesNothing( SessionFileAction action, RedactionMode mode )
    {
        var app = Start( );
        var capture = DrawWaiting( app, mode );
        var request = Assert.Single( app.Sessions.Request( action, "Lecture" ).Effects.OfType<SessionFileRequest>( ) );

        var late = Deliver( app, capture );

        AssertSecured( app, request.Snapshot );
        AssertSecured( app, app.State.Session );
        Assert.Null( app.State.Viewport.Frozen );
        Assert.Empty( late.Effects.OfType<InstallFrozenAsset>( ) );
    }

    [Fact]
    public void AnOpenThatAsksForAFileTakesTheWaitingRedactionToo( )
    {
        var app = Start( );
        DrawWaiting( app, RedactionMode.Blur );

        var request = Assert.Single( app.Sessions.Request( SessionFileAction.Open ).Effects.OfType<SessionFileRequest>( ) );

        Assert.True( request.Choosing );
        AssertSecured( app, request.Snapshot );
    }

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void ALateCaptureAddsNothingToTheOpenedSession( RedactionMode mode )
    {
        var app = Start( );
        var capture = DrawWaiting( app, mode );
        var request = Assert.Single( app.Sessions.Request( SessionFileAction.Open, "Lecture" ).Effects.OfType<SessionFileRequest>( ) );
        var opened = Session.Create( "Opened" );
        app.Handle( new Completed( 0, request.Operation, OperationCompletion.Of( new SessionFileResolved( opened, true, true, "Opened" ) ) ) );

        var late = Deliver( app, capture );

        AssertSecured( app, request.Snapshot );
        Assert.Same( opened.Document, app.State.Session.Document );
        Assert.Null( app.State.Viewport.Frozen );
        Assert.Empty( late.Effects.OfType<InstallFrozenAsset>( ) );
    }

    [Theory]
    [InlineData( false, SessionFileAction.Open, "Lecture" )]
    [InlineData( true, SessionFileAction.New, "not/a/name" )]
    [InlineData( true, SessionFileAction.New, null )]
    public void ARequestThatDoesNotStartLeavesTheRedactionWaiting( bool available, SessionFileAction action, string? target )
    {
        var app = Start( available );
        var capture = DrawWaiting( app, RedactionMode.Blur );

        var effects = app.Sessions.Request( action, target ).Effects;

        Assert.Empty( effects.OfType<SessionFileRequest>( ) );
        Assert.Empty( app.State.Scene.Shapes );

        Deliver( app, capture );

        Assert.Equal( RedactionMode.Blur, Assert.IsType<RedactionShape>( Assert.Single( app.State.Scene.Shapes ) ).Mode );
    }

    /// <summary>The progress card takes every press until the action ends, so no redaction can start waiting after the snapshot was taken.</summary>
    [Theory]
    [InlineData( 200, 200 )]
    [InlineData( 1200, 200 )]
    public void NothingCanBeDrawnWhileASessionFileActionRuns( float x, float y )
    {
        var app = Start( );
        ChooseRedaction( app, RedactionMode.Blur );
        var request = Assert.Single( app.Sessions.Request( SessionFileAction.Open, "Lecture" ).Effects.OfType<SessionFileRequest>( ) );

        var effects = Drag( app, new( x, y ), new( x + 120, y + 80 ) );

        Assert.Empty( effects.OfType<CaptureBackground>( ) );
        Assert.False( app.State.Operations.IsBusy( OperationSlot.RedactionFreeze ) );
        Assert.Same( request.Snapshot.Document, app.State.Session.Document );
    }

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void ASaveTakesTheWaitingRedactionAsSecure( RedactionMode mode )
    {
        var app = Start( );
        var capture = DrawWaiting( app, mode );

        var effects = app.Execute( CommandNames.SaveSession ).Effects;

        var save = Assert.Single( effects.OfType<SaveSession>( ) );
        AssertSecured( app, save.Snapshot );
        AssertSecured( app, app.State.Session );

        // The capture is cancelled before the save starts.
        var cancel = Assert.Single( effects.OfType<CancelOperation>( ) );
        Assert.Equal( capture.Operation, cancel.Operation );
        Assert.True( effects.IndexOf( cancel ) < effects.IndexOf( save ) );
    }

    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public void ACaptureThatArrivesAfterASaveChangesNothing( RedactionMode mode )
    {
        var app = Start( );
        var capture = DrawWaiting( app, mode );
        var first = Save( app );

        var late = Deliver( app, capture );
        var second = Save( app );

        AssertSecured( app, first.Snapshot );
        AssertSecured( app, second.Snapshot );
        AssertSecured( app, app.State.Session );
        Assert.Null( app.State.Viewport.Frozen );
        Assert.Empty( late.Effects.OfType<InstallFrozenAsset>( ) );
    }

    [Fact]
    public void ASaveWithSavingTurnedOffLeavesTheRedactionWaiting( )
    {
        var app = Start( config: new( ) { Session = new( ) { Save = false } } );
        var capture = DrawWaiting( app, RedactionMode.Blur );

        AssertRefusedSaveLeavesWaiting( app, capture );
    }

    [Fact]
    public void ASaveWhileTypingLeavesTheRedactionWaiting( )
    {
        var app = Start( );
        var capture = DrawWaiting( app, RedactionMode.Blur );
        app.Execute( CommandNames.EnterTextMode );
        Drag( app, new( 500, 500 ), new( 500, 500 ) );
        Assert.True( app.Typing );

        AssertRefusedSaveLeavesWaiting( app, capture );
    }

    /// <summary>The stroke was built on the page before the redaction, so it ends as it does when the capture arrives.</summary>
    [Fact]
    public void AStrokeHeldDuringASaveEndsAndKeepsTheRedaction( )
    {
        var app = Start( );
        DrawWaiting( app, RedactionMode.Blur );
        app.Execute( CommandNames.EnterPenMode );
        app.Handle( new PointerButton( 0, new( 500, 400 ), MouseButton.Left, true, Modifiers.None ) );
        app.Handle( new PointerMoved( 0, new( 600, 420 ), PointerButtons.Left, Modifiers.None ) );

        var save = Save( app );
        app.Handle( new PointerButton( 0, new( 600, 420 ), MouseButton.Left, false, Modifiers.None ) );

        AssertSecured( app, save.Snapshot );
        AssertSecured( app, app.State.Session );
    }

    private static InteractionRuntime Start( bool available = true, AppConfig? config = null )
    {
        var app = new InteractionRuntime( config ?? new( ), new ManualTimeProvider( ), new TestTextLayout( ), new( 1000, 700 ) );
        app.ConfigureSessions( new( "Current", FileOperationsAvailable: available ) );

        return app;
    }

    /// <summary>Draws a redaction over the live desktop and returns the capture it waits for; it is not on the page yet.</summary>
    private static CaptureBackground DrawWaiting( InteractionRuntime app, RedactionMode mode )
    {
        ChooseRedaction( app, mode );
        var effects = Drag( app, new( Drawn.Left, Drawn.Top ), new( Drawn.Right, Drawn.Bottom ) );
        Assert.Empty( app.State.Scene.Shapes );

        return Assert.Single( effects.OfType<CaptureBackground>( ) );
    }

    private static void ChooseRedaction( InteractionRuntime app, RedactionMode mode )
    {
        app.Execute( CommandNames.EnterRedactionMode );
        app.Execute( mode == RedactionMode.Blur ? CommandNames.RedactionBlur : CommandNames.RedactionPixelate );
    }

    private static List<Effect> Drag( InteractionRuntime app, Point2 from, Point2 to )
    {
        var pressed = app.Handle( new PointerButton( 0, from, MouseButton.Left, true, Modifiers.None ) );
        var moved = app.Handle( new PointerMoved( 0, to, PointerButtons.Left, Modifiers.None ) );
        var released = app.Handle( new PointerButton( 0, to, MouseButton.Left, false, Modifiers.None ) );

        return [.. pressed.Effects, .. moved.Effects, .. released.Effects];
    }

    private static SaveSession Save( InteractionRuntime app ) =>
        Assert.Single( app.Execute( CommandNames.SaveSession ).Effects.OfType<SaveSession>( ) );

    private static void AssertRefusedSaveLeavesWaiting( InteractionRuntime app, CaptureBackground capture )
    {
        var effects = app.Execute( CommandNames.SaveSession ).Effects;

        Assert.Empty( effects.OfType<SaveSession>( ) );
        Assert.Empty( app.State.Scene.Shapes );

        Deliver( app, capture );

        Assert.Equal( RedactionMode.Blur, Assert.IsType<RedactionShape>( Assert.Single( app.State.Scene.Shapes ) ).Mode );
    }

    private static Outcome Deliver( InteractionRuntime app, CaptureBackground capture )
    {
        var pixels = new FrozenBackground( new( new string( 'c', 64 ) ), true );
        var captured = new FrozenCaptured( capture.Scene, pixels, new byte[] { 1 } );

        return app.Handle( new Completed( 0, capture.Operation, OperationCompletion.Of( captured ) ) );
    }

    private static void AssertSecured( InteractionRuntime app, Session session )
    {
        var redaction = Assert.IsType<RedactionShape>( Assert.Single( session.Document.Active.Shapes ) );

        Assert.Equal( RedactionMode.Secure, redaction.Mode );
        Assert.Equal( Drawn, app.State.Kinds.WorldBounds( redaction, app.State.ShapeContext ) );
    }
}
