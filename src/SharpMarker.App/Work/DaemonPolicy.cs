namespace SharpMarker.App;

internal enum DaemonAction
{
    None, Show, Hide
}

/// <summary>
/// The daemon's activation debounce. Whether a showing is wanted is the showing's own (<see cref="ShowingState.WantsShowing"/>); this only
/// says what a toggle does to it, and ignores one that comes sooner than <paramref name="debounce"/> after the last one taken.
/// </summary>
internal sealed class DaemonPolicy( TimeSpan debounce, long frequency )
{
    private long? _lastActivation;

    /// <summary>A toggle at <paramref name="timestamp"/> hides a showing that is <paramref name="wanted"/> and shows one that is not.</summary>
    internal DaemonAction Toggle( long timestamp, bool wanted )
    {
        if ( _lastActivation is { } previous && (timestamp - previous) / ( double ) frequency < debounce.TotalSeconds )
        {
            return DaemonAction.None;
        }

        _lastActivation = timestamp;

        return wanted ? DaemonAction.Hide : DaemonAction.Show;
    }
}
