using SharpMarker.Services;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class RecentScreenshotActionTests
{
    [Theory]
    [InlineData( TrayActionNames.RevealScreenshot )]
    [InlineData( TrayActionNames.CopyScreenshot )]
    public async Task AScreenshotTrayActionReportsAMissingFileWhenTheWorkerReturns( string action )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        var missing = Path.Combine( Path.GetTempPath( ), $"{Guid.NewGuid( ):N}.png" );

        daemon.Handle( new TrayRequested( new( action, missing ) ) );

        var pending = await ReadHistoryAsync( );
        Assert.Null( Assert.Single( pending.Entries ).Refusal );

        daemon.DrainUntil<RecentScreenshotsChanged>( _ => true );

        var completed = await ReadHistoryAsync( );
        var receipt = Assert.Single( completed.Entries );
        Assert.Equal( action, receipt.Command );
        Assert.Equal( daemon.Controller.UiText.Capture.RecentScreenshotMissing, receipt.Refusal );

        Task<ReceivedCommandsReport> ReadHistoryAsync( )
        {
            var read = new CommandHistoryRequest( false );
            daemon.Handle( new CommandHistoryAsked( read ) );

            return read.Answer;
        }
    }
}
