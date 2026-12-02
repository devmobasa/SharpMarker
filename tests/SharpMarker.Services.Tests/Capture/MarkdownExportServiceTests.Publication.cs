using System.Runtime.Versioning;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Capture;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

public sealed partial class MarkdownExportServiceTests
{
    private const int PublicationRaces = 2000;

    private static readonly TimeSpan RaceGuard = TimeSpan.FromSeconds( 30 );

    [Fact]
    [SupportedOSPlatform( "linux" )]
    [Trait( "Category", "Linux" )]
    public void ACompetingEmptyDirectoryIsNeverReplacedDuringPublication( )
    {
        Assert.SkipUnless( OperatingSystem.IsLinux( ), "This test exercises Linux behaviour." );

        using var fixture = new ExportFixture( 1 );
        using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        using var rendezvous = new Barrier( 2 );
        var destination = "";
        var claimed = false;
        var claimedMode = default( UnixFileMode );
        Exception? competitorFailure = null;
        const UnixFileMode claimMode = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupExecute;
        var competitor = new Thread( ( ) =>
        {
            try
            {
                for ( var attempt = 0; attempt < PublicationRaces; attempt++ )
                {
                    Assert.True( rendezvous.SignalAndWait( RaceGuard, stop.Token ) );
                    Thread.SpinWait( attempt );
                    claimed = DirectoryClaim.TryCreate( destination, claimMode );
                    if ( claimed )
                    {
                        claimedMode = File.GetUnixFileMode( destination );
                    }

                    Assert.True( rendezvous.SignalAndWait( RaceGuard, stop.Token ) );
                }
            }
            catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
            {
            }
            catch ( Exception error )
            {
                competitorFailure = error;
                stop.Cancel( );
            }
        } )
        { IsBackground = true };

        competitor.Start( );
        try
        {
            var files = FileOperations.Durable with
            {
                FlushDirectory = path =>
                {
                    FileOperations.Durable.FlushDirectory( path );
                    if ( path != fixture.Root )
                    {
                        Assert.True( rendezvous.SignalAndWait( RaceGuard, stop.Token ) );
                    }
                }
            };

            var exporter = new MarkdownExportService( files );
            for ( var attempt = 0; attempt < PublicationRaces; attempt++ )
            {
                var name = "race-" + attempt;
                destination = Path.Combine( fixture.Root, name );
                var request = fixture.Request with { Name = name };
                var result = exporter.Save( request, fixture.Capture, new( ), 1, _ => null, DateTimeOffset.UnixEpoch, stop.Token );
                Assert.True( rendezvous.SignalAndWait( RaceGuard, stop.Token ) );
                var file = Assert.IsType<CaptureFileResult.Published>( result );
                if ( claimed )
                {
                    Assert.Equal( claimedMode, File.GetUnixFileMode( destination ) );
                    Assert.Empty( Directory.GetFileSystemEntries( destination ) );
                    Assert.Equal( Path.Combine( fixture.Root, name + "_1", "board.md" ), file.Path );
                }
            }
        }
        finally
        {
            stop.Cancel( );
            Assert.True( competitor.Join( RaceGuard ) );
            Assert.Null( competitorFailure );
        }
    }
}
