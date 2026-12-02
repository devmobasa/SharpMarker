using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

[Trait( "Category", "Linux" )]
public sealed class OwnerWorkerTests
{
    [Fact]
    public async Task CleanupTimeoutStopsTheWorkerThenWaitsForEofBeforeStoppingPrivateSessions( )
    {
        using var work = new Workspace( );
        using var unrelated = System.Diagnostics.Process.Start( new System.Diagnostics.ProcessStartInfo( "/bin/sleep", "30" ) { UseShellExecute = false } )!;
        var released = Path.Combine( work.Root, "released" );
        var ready = Path.Combine( work.Root, "ready" );
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        try
        {
            var worker = OwnerWorker.Run( "/bin/bash", [
                "-c",
                "trap '' TERM; exec 3> >(setsid /bin/sh -c 'cat >/dev/null; printf released > \"$1\"' helper \"$1\"); " + "printf ready > \"$2\"; sleep 30",
                "worker", released, ready
            ], work.Root, new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" }, cancel.Token, cleanupBudget: TimeSpan.FromMilliseconds( 100 ) );

            var began = System.Diagnostics.Stopwatch.StartNew( );
            while ( !File.Exists( ready ) && !worker.IsCompleted && began.Elapsed < TimeSpan.FromSeconds( 3 ) )
            {
                await Task.Delay( 10, TestContext.Current.CancellationToken );
            }

            Assert.True( File.Exists( ready ), "Worker did not reach its cleanup fixture." );
            cancel.Cancel( );
            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => worker );
            Assert.Equal( "released", File.ReadAllText( released ) );
            Assert.False( unrelated.HasExited );
        }
        finally
        {
            unrelated.Kill( );
            await unrelated.WaitForExitAsync( TestContext.Current.CancellationToken );
        }
    }

    [Fact]
    public async Task AWorkerFailureIsReportedAsFailure( )
    {
        using var work = new Workspace( );
        await Assert.ThrowsAsync<IOException>( ( ) => OwnerWorker.Run( "/bin/sh", ["-c", "exit 7"], work.Root,
            new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" }, TestContext.Current.CancellationToken ) );
    }
}
