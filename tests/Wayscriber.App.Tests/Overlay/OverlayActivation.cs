using Wayscriber.App;
using Wayscriber.Platform.Wayland;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

/// <summary>Waits for an overlay that a test made by hand and drives without the owner loop.</summary>
internal static class OverlayActivation
{
    private const int StepPauseMilliseconds = 5;

    /// <summary>
    /// Steps <paramref name="overlay"/> until it has activated, which includes its first committed frame, and fails with what it asked of
    /// <paramref name="server"/> when it has not within the hang guard.
    /// </summary>
    internal static void StepUntilActivated( WaylandOverlayRuntime overlay, OwnerCompletionQueue<OwnerResult> queue, Action<OwnerResult> handle,
        FakeWaylandCompositor server )
    {
        var limit = TimeSpan.FromSeconds( TestTimeouts.HandshakeGuardSeconds );
        var waited = System.Diagnostics.Stopwatch.StartNew( );
        while ( !overlay.HasActivated && waited.Elapsed < limit )
        {
            overlay.Step( queue, handle, TimeSpan.Zero );
            Thread.Sleep( StepPauseMilliseconds );
        }

        var requests = string.Join( "\n", server.Requests );
        Assert.True( overlay.HasActivated, $"The overlay did not activate within {limit}. Exit reason - {overlay.ExitReason}. Requests -\n{requests}" );
    }
}
