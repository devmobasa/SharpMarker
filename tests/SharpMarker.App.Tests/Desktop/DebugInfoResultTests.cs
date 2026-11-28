using System.Runtime.Versioning;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Tray;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class DebugInfoResultTests
{
    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void AMissingClipboardHelperOffersSetupWhenCopyingDebugInfo( )
    {
        using var daemon = new DaemonControlTests.Daemon( debugInfo: _ => Task.FromResult( DaemonControlTests.Report( ) ) );
        daemon.UseClipboard( new ClipboardService( TimeProvider.System, writer: "/nonexistent-wayscriber-test-wl-copy" ) );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.Handle( new TrayRequested( new( "copy_debug_info" ) ) );
        daemon.DrainUntil<DebugInfoCopied>( _ => true );
        daemon.AfterOwnerStep( );

        Assert.Contains( daemon.Controller.Build( ), node => node.Payload is WidgetVisual { Label: "Setup check" } );
    }

}
