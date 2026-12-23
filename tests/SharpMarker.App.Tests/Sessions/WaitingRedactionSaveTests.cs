using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;
using Daemon = SharpMarker.App.Tests.DaemonControlTests.Daemon;

namespace SharpMarker.App.Tests;

/// <summary>
/// What the session file holds of a Blur or Pixelate that still waits for its picture of the desktop: a save that was asked for writes it as
/// Secure, and the automatic save leaves it waiting on purpose.
/// </summary>
[Collection( "Native overlay" )]
public sealed class WaitingRedactionSaveTests
{
    [Theory]
    [InlineData( RedactionMode.Blur )]
    [InlineData( RedactionMode.Pixelate )]
    public async Task ARemoteSaveThatWaitsAnswersForTheFileWithTheRedaction( RedactionMode mode )
    {
        using var daemon = new Daemon( save: true, time: new ManualTimeProvider( ) );
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, Finished: true ) );
        DrawWaiting( daemon.Controller, mode );
        var received = new RemoteAsked( new( RemoteRequestKind.Command, CommandNames.SaveSession, Wait: true ), TestContext.Current.CancellationToken );

        daemon.Handle( received );
        daemon.DrainUntil( ( ) => received.Reply.IsCompleted );

        Assert.Equal( RemoteReplyCode.Done, (await received.Reply).Code );
        Assert.Equal( RedactionMode.Secure, Assert.IsType<RedactionShape>( Assert.Single( SavedShapes( daemon ) ) ).Mode );
    }

    [Fact]
    public void AnAutomaticSaveLeavesTheRedactionWaiting( )
    {
        var interval = TimeSpan.FromSeconds( 1 );
        var time = new ManualTimeProvider( );
        using var daemon = new Daemon( save: true, autosaveSeconds: ( int ) interval.TotalSeconds, time: time );
        var controller = daemon.Controller;
        Drag( controller, new( 200, 500 ), new( 300, 540 ) );
        var stroke = Assert.Single( controller.State.Scene.Shapes );
        var capture = DrawWaiting( controller, RedactionMode.Blur );
        daemon.Sessions.Observe( );

        time.Advance( interval );
        daemon.Sessions.AfterStep( );
        daemon.DrainUntil( ( ) => File.Exists( daemon.Persistence.ActivePath ) && !daemon.Persistence.Saving );

        Assert.Equal( stroke.Id, Assert.Single( SavedShapes( daemon ) ).Id );
        Assert.True( controller.State.Operations.IsBusy( OperationSlot.RedactionFreeze ) );

        Deliver( controller, capture );

        Assert.Equal( RedactionMode.Blur, Assert.Single( controller.State.Scene.Shapes.OfType<RedactionShape>( ) ).Mode );
    }

    /// <summary>Draws a redaction over the live desktop and returns the capture it waits for, which no worker takes; it is not on the page yet.</summary>
    private static CaptureBackground DrawWaiting( InteractionController controller, RedactionMode mode )
    {
        controller.Execute( CommandNames.EnterRedactionMode );
        controller.Execute( mode == RedactionMode.Blur ? CommandNames.RedactionBlur : CommandNames.RedactionPixelate );
        var released = Drag( controller, new( 200, 300 ), new( 300, 380 ) );
        Assert.Empty( controller.State.Scene.Shapes.OfType<RedactionShape>( ) );

        return Assert.Single( released.Effects.OfType<CaptureBackground>( ) );
    }

    private static Outcome Drag( InteractionController controller, Point2 from, Point2 to )
    {
        controller.Handle( new PointerButton( 0, from, MouseButton.Left, true, Modifiers.None ) );
        controller.Handle( new PointerMoved( 0, to, PointerButtons.Left, Modifiers.None ) );

        return controller.Handle( new PointerButton( 0, to, MouseButton.Left, false, Modifiers.None ) );
    }

    private static void Deliver( InteractionController controller, CaptureBackground capture )
    {
        var pixels = new FrozenBackground( new( new string( 'c', 64 ) ), true );
        var captured = new FrozenCaptured( capture.Scene, pixels, new byte[] { 1 } );

        controller.Handle( new Completed( 0, capture.Operation, OperationCompletion.Of( captured ) ) );
    }

    private static Shape[] SavedShapes( Daemon daemon )
    {
        using var store = new SessionStore( daemon.Persistence.ActivePath );
        using var saved = store.Load( ).Value;
        Assert.NotNull( saved );

        return [.. saved.Session.Document.Active.Shapes];
    }
}
