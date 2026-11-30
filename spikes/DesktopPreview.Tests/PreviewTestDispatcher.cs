using System.Diagnostics;
using Avalonia.Threading;

namespace SharpMarker.DesktopPreview.Tests;

internal static class PreviewTestDispatcher
{
    private const int PollMilliseconds = 25;

    private const int WaitTimeoutSeconds = 8;

    /// <summary>Runs the dispatcher, its timers included, until the condition holds or the time is up.</summary>
    internal static async Task RunAsync( TimeSpan limit, Func<bool> done )
    {
        var started = Stopwatch.GetTimestamp( );
        while ( ShouldKeepRunning( done, started, limit ) )
        {
            Dispatcher.UIThread.RunJobs( );
            await Task.Delay( PollMilliseconds, TestContext.Current.CancellationToken );
        }
    }

    internal static async Task WaitUntilAsync( Func<bool> done, string description )
    {
        await RunAsync( TimeSpan.FromSeconds( WaitTimeoutSeconds ), done );

        Assert.True( done( ), $"Timed out after {WaitTimeoutSeconds} seconds waiting for {description}." );
    }

    private static bool ShouldKeepRunning( Func<bool> done, long started, TimeSpan limit ) =>
        !done( ) && Stopwatch.GetElapsedTime( started ) < limit;
}
