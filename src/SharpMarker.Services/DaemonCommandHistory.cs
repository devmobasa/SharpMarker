using System.Collections.Immutable;

namespace SharpMarker.Services;

/// <summary>A socket question posted to the owner. A timed-out client cannot change a later read or block the owner.</summary>
public sealed class CommandHistoryRequest( bool clear, bool performanceOnly = false, bool shortcutOnly = false )
{
    private readonly TaskCompletionSource<ReceivedCommandsReport> _answer = new( TaskCreationOptions.RunContinuationsAsynchronously );

    public bool Clear => clear;

    public bool PerformanceOnly => performanceOnly;

    public bool ShortcutOnly => shortcutOnly;

    public Task<ReceivedCommandsReport> Answer => _answer.Task;

    public void Complete( ImmutableArray<ReceivedCommand> entries, FramePerformance? performance = null,
        ToggleShortcutState? toggleShortcut = null ) =>
        _answer.TrySetResult( new( ReceivedCommandsState.Available, entries )
        {
            Performance = shortcutOnly ? null : performance ?? FramePerformance.Unsupported,
            ToggleShortcut = toggleShortcut
        } );

}

/// <summary>Versioned, read-only by default, with a one-second budget for connection, owner response and reply together.</summary>
public static class DaemonCommandHistory
{
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds( 1 );

    public static Task<ReceivedCommandsReport> ReadAsync( string directory, bool clear, CancellationToken stop = default ) =>
        ActivationListener.ReadHistoryAsync( directory, clear, stop );

    public static Task<ReceivedCommandsReport> ReadToggleShortcutAsync( string directory, CancellationToken stop = default ) =>
        ActivationListener.ReadHistoryAsync( directory, false, stop, shortcutOnly: true );

    public static async Task<FramePerformance> ReadPerformanceAsync( string directory, CancellationToken stop = default )
    {
        var report = await ActivationListener.ReadHistoryAsync( directory, false, stop, performanceOnly: true ).ConfigureAwait( false );

        return report.Performance ?? FramePerformance.Unsupported;
    }
}
