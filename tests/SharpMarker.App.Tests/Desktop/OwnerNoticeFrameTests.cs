using System.Runtime.Versioning;
using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Tray;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
[SupportedOSPlatform( "linux" )]
public sealed class OwnerNoticeFrameTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void HelperFeedbackPublishedAfterAnIdleStepPaintsItsSetupButton( bool clipboard )
    {
        using var daemon = new DaemonControlTests.Daemon( debugInfo: _ => Task.FromResult( DaemonControlTests.Report( ) ) );
        daemon.UseClipboard( new ClipboardService( TimeProvider.System, writer: "/nonexistent-wayscriber-test-wl-copy" ) );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.PumpUntil( ( ) => false, TimeSpan.FromMilliseconds( 300 ) );
        if ( clipboard )
        {
            daemon.Handle( new TrayRequested( new( "copy_debug_info" ) ) );
            daemon.DrainUntil<DebugInfoCopied>( _ => true );
            daemon.Step( "StepOwner" )( );
        }
        else
        {
            daemon.Handle( new DesktopNotificationFinished( new FixedWorkerNotice( WorkerNoticeId.NotificationHelperMissing ) ) );
        }

        daemon.AfterOwnerStep( );
        var point = daemon.Controller
            .Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Setup check" } ).Bounds.Center;
        var before = daemon.Overlay!.ShownPixel( point );
        Assert.NotNull( before );
        daemon.PumpUntil( ( ) => daemon.Overlay.ShownPixel( point ) != before );

        Assert.NotEqual( before, daemon.Overlay.ShownPixel( point ) );
    }
}
