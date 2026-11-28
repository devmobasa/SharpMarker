using SharpMarker.Config;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class MissingNotificationResultTests
{
    [Fact]
    public void AHiddenNotificationFailureOffersTheSetupCheckAtTheNextShowing( )
    {
        using var daemon = new DaemonControlTests.Daemon( launch: ["--active"] );
        daemon.Handle( new DesktopNotificationFinished( new FixedWorkerNotice( WorkerNoticeId.NotificationHelperMissing ) ) );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.AfterOwnerStep( );
        var point = daemon.Controller.Build( ).Single( node => node.Payload is WidgetVisual { Label: "Setup check" } ).Bounds.Center;
        daemon.Controller.Handle( new PointerButton( 0, point, MouseButton.Left, true, Modifiers.None ) );
        var result = daemon.Controller.Handle( new PointerButton( 0, point, MouseButton.Left, false, Modifiers.None ) );
        Assert.Equal( "diagnostics", Assert.Single( result.Effects.OfType<LaunchConfigurator>( ) ).Section );
    }
}
