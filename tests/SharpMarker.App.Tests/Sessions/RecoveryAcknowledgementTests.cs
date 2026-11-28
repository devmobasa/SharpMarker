using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class RecoveryAcknowledgementTests
{
    [Fact]
    public void RecoveryDiscoveryScansADirectoryAliasOnlyOnce( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-recovery-alias-" );
        try
        {
            var target = new SessionPathFixture( root.FullName, "normal-alias" );
            var path = Path.Combine( target.ActualDirectory, "Drawing.recovery-" +
                                                             Guid
                                                                 .NewGuid( )
                                                                 .ToString( "N" ) +
                                                             ".wayscriber" );

            using var snapshot = new StoredSession( Session.Create( ), 0, "unused.assets", DateTimeOffset.UtcNow );
            var result = new SessionOperations( ).SaveRecovery( snapshot, path );
            using var saved = result.Active?.Value;
            Assert.True( result.Success );
            var catalogue = new SessionCatalogue( Path.Combine( root.FullName, "catalogue.json" ) );
            var entries = RecoveryNotices.Find( catalogue, target.ActualDirectory, target.DirectoryPath );

            Assert.Equal( path, Assert.Single( entries )
                .Path );

            Assert.Single( catalogue.Load( )
                .Entries );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>
    /// Dismissing the recovery notice while the startup task is still scanning recordings keeps shutdown waiting for that task too. The
    /// acknowledgement once replaced it, so shutdown stopped waiting for the scan.
    /// </summary>
    [Fact]
    public void DismissingWhileTheStartupScanRunsKeepsWaitingForTheScan( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-recovery-chain-" );
        try
        {
            var scanning = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
            var recoveries = new RecoveryNotices( scanning.Task, NullLogger.Instance );
            var gone = Path.Combine( root.FullName, "Gone.recovery-0.wayscriber" );
            var missing = new CatalogueEntry( Guid.NewGuid( ), "Gone", gone, DateTimeOffset.UtcNow, null, null );
            recoveries.Found( [missing] );

            recoveries.Dismiss( );
            var waited = recoveries.Work;

            Assert.False( SpinWait.SpinUntil( ( ) => waited.IsCompleted, TimeSpan.FromMilliseconds( 300 ) ) );
            scanning.SetResult( );
            Assert.True( SpinWait.SpinUntil( ( ) => waited.IsCompleted, TimeSpan.FromSeconds( 10 ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
