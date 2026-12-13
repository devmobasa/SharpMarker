using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Capture;

namespace SharpMarker.App.Tests;

/// <summary>A numbered SVG export that stops part way never deletes a file it published; the failure names those files and why it stopped.</summary>
public sealed class SvgBatchDeliveryTests
{
    [Fact]
    public async Task EachBatchCollectsStaleFilesOnceAndKeepsRecentTemporaries( )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var fresh = Path.Combine( root.FullName, $".capture.tmp-{Guid.NewGuid( ):N}" );
            var stale = Path.Combine( root.FullName, $".capture.tmp-{Guid.NewGuid( ):N}" );
            File.WriteAllText( fresh, "busy" );
            File.WriteAllText( stale, "old" );
            File.SetLastWriteTimeUtc( stale, DateTime.UnixEpoch );
            var checks = 0;

            bool Inspect( string path )
            {
                if ( path == fresh )
                {
                    checks++;
                }

                return FileOperations.Durable.IsRegularFile( path );
            }

            var files = FileOperations.Durable with { IsRegularFile = Inspect };
            for ( var batch = 1; batch <= 2; batch++ )
            {
                using var result = await Deliver( root, files, TestContext.Current.CancellationToken );

                Assert.Null( result.Failure );
                Assert.Equal( batch, checks );
                Assert.True( File.Exists( fresh ) );
                Assert.False( File.Exists( stale ) );
            }

            Assert.Equal( 4, root.GetFiles( "*.svg" ).Length );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task CancellationAfterTheFirstPublicationKeepsThatFileAndNamesIt( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-svg-cancel-" );
        try
        {
            var existing = Path.Combine( root.FullName, "Earlier.svg" );
            File.WriteAllText( existing, "keep" );
            using var stop = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            var flushes = 0;
            var files = FileOperations.Durable with
            {
                FlushDirectory = directory =>
                {
                    FileOperations.Durable.FlushDirectory( directory );
                    flushes++;
                    stop.Cancel( );
                }
            };

            var completion = await Deliver( root, files, stop.Token );

            var kept = Assert.IsType<SvgPagesKeptNotice>( completion.Failure?.Feedback );
            var first = Path.Combine( root.FullName, "Batch-1.svg" );
            Assert.Equal( 1, flushes );
            Assert.Equal( [first], kept.Pages );
            Assert.Equal( new FixedWorkerNotice( WorkerNoticeId.OperationCanceled ), kept.Reason );
            Assert.Equal( [first, existing], Directory.GetFiles( root.FullName ).Order( StringComparer.Ordinal ) );
            Assert.Equal( "keep", File.ReadAllText( existing ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public async Task AFailedSecondPublicationKeepsTheFirstFileAndNamesItWithTheFailure( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-svg-failure-" );
        try
        {
            var moves = 0;
            var files = FileOperations.Durable with
            {
                Move = ( source, destination, replace ) =>
                {
                    if ( ++moves == 2 )
                    {
                        throw new IOException( "Second publication refused" );
                    }

                    File.Move( source, destination, replace );
                }
            };

            var completion = await Deliver( root, files, TestContext.Current.CancellationToken );

            var kept = Assert.IsType<SvgPagesKeptNotice>( completion.Failure?.Feedback );
            var first = Path.Combine( root.FullName, "Batch-1.svg" );
            Assert.Equal( [first], kept.Pages );
            Assert.Contains( "Second publication refused", kept.Reason.Diagnostic, StringComparison.Ordinal );
            Assert.Equal( [first], Directory.GetFiles( root.FullName ) );
            Assert.Equal( [1], File.ReadAllBytes( first ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static Task<OperationCompletion<OperationMessage>> Deliver( DirectoryInfo root, FileOperations files, CancellationToken stop )
    {
        var delivery = new CaptureDeliveryService( NullLogger.Instance, new( TimeProvider.System ), files: new( files ) );
        var config = new CaptureConfig { ScreenshotDirectory = root.FullName, FilenameTemplate = "{scene}", Format = "svg" };
        var request = new SaveSvg( new( 1 ), Session.Create( ), [], "Batch", "Board", true );
        SvgFile[] rendered = [new( [1], "First" ), new( [2], "Second" )];

        return SvgBatchDelivery.DeliverAsync( delivery, false, request, rendered, config, stop );
    }
}
