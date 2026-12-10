using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class PendingQuestionShowingTests
{
    [Theory]
    [InlineData( "en", true, "Answer question…" )]
    [InlineData( "zh-CN", false, "回答屏幕标注请求…" )]
    public async Task TheToggleAndLocalizedTrayItemStartMarking( string language, bool toggle, string label )
    {
        using var daemon = new DaemonControlTests.Daemon( language: language );
        ShowingInternals.Move( daemon.Showing, new ShowingState.Open( null!, Finished: true ) );
        Freeze( daemon.Controller );
        var menu = new TrayMenuModel( );
        var text = ApplicationLanguages.Shipped.Resolve( language ).Text.Tray;
        var question = Ask( );
        daemon.Handle( question );
        daemon.Showing.AfterStep( );

        var item = Assert.Single( menu.Capture( daemon.Controller, true, text ).Items, item => item.Label == label );
        Assert.True( item.Enabled );
        Assert.True( daemon.Controller.HasPendingQuestion );
        Assert.Null( daemon.Controller.ScreenQuestionCommandRefusal( CommandNames.TogglePassthrough, daemon.Controller.UiText ) );

        if ( toggle )
        {
            daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );
        }
        else
        {
            daemon.Handle( new TrayRequested( item.Action! ) );
        }

        daemon.Showing.AfterStep( );

        Assert.False( daemon.Controller.HasPendingQuestion );
        Assert.NotNull( daemon.Controller.ScreenQuestionCommandRefusal( CommandNames.TogglePassthrough, daemon.Controller.UiText ) );
        Assert.DoesNotContain( menu.Capture( daemon.Controller, true, text ).Items, item => item.Label == label );
        Assert.True( daemon.CurrentShowing.WantsShowing );

        daemon.Controller.Handle( new KeyEvent( TimeProvider.System.GetTimestamp( ), KeyCode.Escape, "", true, false, Modifiers.None ) );
        daemon.Showing.AfterStep( );

        Assert.Equal( RemoteReplyCode.Cancelled, (await question.Reply).Code );
    }

    [Fact]
    public async Task AHiddenOverlayMapsOnlyTheChipWithoutTakingTheKeyboard( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        var before = daemon.Controller.PersistenceSnapshot;
        var question = Ask( );
        daemon.Handle( question );

        daemon.ApplyLifecycle( );
        daemon.PumpUntilShown( );
        daemon.PumpUntil( ( ) => daemon.Requests.Contains( "input populated" ) );

        var overlay = daemon.Overlay;
        Assert.NotNull( overlay );
        Assert.False( overlay.HasActivated );
        Assert.True( daemon.Controller.PassingThrough );
        Assert.NotNull( daemon.Controller.InputArea );
        Assert.Same( before, daemon.Controller.PersistenceSnapshot );
        Assert.Equal( 0, overlay.ShownPixel( new( 100, 300 ) )!.Value.A );
        Assert.Contains( "zwlr_layer_surface_v1.set_keyboard_interactivity none", daemon.Requests );
        Assert.Contains( "input populated", daemon.Requests );
        Assert.DoesNotContain( "input full", daemon.Requests );

        var cancel = Assert.Single( daemon.Controller.Build( ),
            node => node.Payload is WidgetVisual visual && visual.Label == daemon.Controller.UiText.Capture.Cancel );
        var point = cancel.Bounds.Center;
        var stamp = TimeProvider.System.GetTimestamp( );
        daemon.Controller.Handle( new PointerButton( stamp, point, MouseButton.Left, true, Modifiers.None ) );
        daemon.Controller.Handle( new PointerButton( stamp, point, MouseButton.Left, false, Modifiers.None ) );
        daemon.Showing.AfterStep( );

        Assert.Equal( RemoteReplyCode.Cancelled, (await question.Reply).Code );
        Assert.Null( daemon.Overlay );
    }

    private static RemoteAsked Ask( ) =>
        new( new( RemoteRequestKind.Question, Wait: true, Question: new( "Which button?" ) ), TestContext.Current.CancellationToken );

    private static void Freeze( InteractionController controller )
    {
        controller.DirectCapture = true;
        var capture = Assert.Single( controller.Execute( CommandNames.ToggleFreeze ).Effects.OfType<CaptureBackground>( ) );
        var frozen = new FrozenCaptured( capture.Scene, new( new AssetId( new string( 'e', 64 ) ), true ), new byte[] { 1 } );
        controller.Handle( new Completed( TimeProvider.System.GetTimestamp( ), capture.Operation, OperationCompletion.Of( frozen ) ) );
    }
}
