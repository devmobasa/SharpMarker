using SharpMarker.Config.Storage;

namespace SharpMarker.Config.Tests;

[System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
public sealed class FileLockBudgetTests
{
    [Fact]
    public void WriterLocksKeepTheTwoSecondDefaultAndHonorAnExhaustedBudget( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-lock-budget-" );

        try
        {
            Assert.Equal( TimeSpan.FromSeconds( 2 ), FileOperations.Durable.LockRetryBudget );
            var path = Path.Combine( root.FullName, "writer.lock" );
            var files = FileOperations.Durable with { LockRetryBudget = TimeSpan.Zero };
            using var refused = files.TryLock( path );

            Assert.Null( refused );
            Assert.False( File.Exists( path ) );

            using var acquired = FileOperations.Durable.TryLock( path );
            Assert.NotNull( acquired );
            Assert.True( NativeFiles.IsLocked( path ) );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    [Fact]
    public void ASingleAttemptCreatesTheLockAndRefusesAHeldOneWithoutWaiting( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-lock-once-" );

        try
        {
            var path = Path.Combine( root.FullName, "owner.lock" );
            using var owner = NativeFiles.TryLockOnce( path );
            Assert.NotNull( owner );
            var clock = System.Diagnostics.Stopwatch.StartNew( );

            using var refused = NativeFiles.TryLockOnce( path );

            Assert.Null( refused );
            Assert.InRange( clock.Elapsed, TimeSpan.Zero, FileOperations.Durable.LockRetryBudget / 4 );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }
}
