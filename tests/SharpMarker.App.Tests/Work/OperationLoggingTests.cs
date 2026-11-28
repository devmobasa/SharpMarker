using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;
using SharpMarker.App;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class OperationLoggingTests
{
    [Theory]
    [InlineData( "complete" )]
    [InlineData( "cancel" )]
    [InlineData( "expire" )]
    [InlineData( "hide" )]
    public void OverlayHoldsLogTheirIdentityAndKindAtStartAndRetirement( string ending )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        var log = new RecordingLogger( );
        daemon.Field( "_logger", log );
        var operations = daemon.Controller.State.Operations;
        var admitted = operations.Admit( OperationSlot.Capture, daemon.Controller.UiText.Operations );
        switch ( ending )
        {
            case "complete":
                daemon.Handle( new ServiceCompleted( admitted.Id, OperationCompletion<OperationMessage>.Noted( WorkerNoticeId.OperationCanceled ) ) );

                break;
            case "cancel":
                operations.Cancel( OperationSlot.Capture );

                break;
            case "expire":
                operations.Expire( operations.NextDeadline!.Value );

                break;
            default:
                daemon.Hide( );

                break;
        }

        // An acknowledgement after retirement cannot produce a second end.
        operations.Complete( admitted.Id, out _ );
        var messages = log.Entries.Where( entry => entry.Level == LogLevel.Information ).Select( entry => entry.Message ).ToArray( );
        Assert.Equal( new[] { "Overlay operation 1 (capture) Started.", "Overlay operation 1 (capture) Ended." }, messages );
    }

    [Fact]
    [SupportedOSPlatform( "linux" )]
    public void ARefusedShowLogsTheBlockingIdentityAndKindAtInformation( )
    {
        using var notifier = new StandInTool( "printf '73\\n'\n" );
        using var daemon = new DaemonControlTests.Daemon( tools: TestDesktopTools.Create( ) with { Notifier = notifier.Path } );
        var log = new RecordingLogger( );
        ShowingInternals.Field( daemon.Showing, "_logger", log );
        daemon.Controller.State.Operations.Admit( OperationSlot.Configurator, daemon.Controller.UiText.Operations );

        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycleWithoutCompositor( );

        Assert.Contains( log.Entries, entry => entry.Level == LogLevel.Information &&
            entry.Message == "Show overlay refused by operation 1 (configurator)." );
    }
}
