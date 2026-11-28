using SharpMarker.Foundation;

namespace SharpMarker.Config;

/// <summary>
/// How one directory of a watched chain is watched: trusted, waiting to be tried again, or watched again but not trusted until a quiet
/// probation ends. A directory with none of these is <see cref="Unwatched"/>, and the settings watcher keeps no entry for it. Only
/// <see cref="After"/> leads to another state; an event a state does not take leaves it as it is. A retry cannot hold a probation end, so a
/// directory without a watcher is never waited on as if it were on probation.
/// </summary>
internal closed record DirectoryWatch
{
    /// <summary>How long a watch that came back must stay quiet before it counts as healthy.</summary>
    internal const int ProbationSeconds = 5;

    private const int MostRetrySeconds = 30;

    /// <summary>The waits between tries: a second the first time, then twice the last wait, up to the longest.</summary>
    private static readonly Backoff RetryWaits = new( TimeSpan.FromSeconds( 1 ), TimeSpan.FromSeconds( MostRetrySeconds ) );

    /// <summary>No watcher and no failure to remember: a directory new to the chain, one that left it, or one the chain's change unwatched.</summary>
    internal static readonly DirectoryWatch Unwatched = new UnwatchedDirectory( );

    private DirectoryWatch( )
    {
    }

    /// <summary>The directory's watcher, while it has one.</summary>
    internal FileSystemWatcher? Watcher => this switch
    {
        Watching watching => watching.Current,
        Probation probation => probation.Current,
        UnwatchedDirectory or Retrying => null
    };

    /// <summary>The directory counts as lost: its watch failed, or came back and is not trusted yet.</summary>
    internal bool IsLost => this is Retrying or Probation;

    /// <summary>When the worker must look at the directory again: the retry's due time or the probation's end; null while it need not.</summary>
    internal long? NextDeadline => this switch
    {
        Retrying retrying => retrying.Due,
        Probation probation => probation.Until,
        UnwatchedDirectory or Watching => null
    };

    /// <summary>Whether the directory is to be watched at <paramref name="now"/>: it has no state, or its retry is due.</summary>
    internal bool IsDueForWatch( long now ) => this is UnwatchedDirectory || this is Retrying retrying && now >= retrying.Due;

    /// <summary>
    /// The state <paramref name="change"/> leads to at <paramref name="now"/>, on a clock of <paramref name="frequency"/> ticks a second. A
    /// watch that comes back after a failure goes on probation; a failure, whenever it comes, waits for a retry twice as long as the last
    /// one, up to thirty seconds; a change in the chain's structure unwatches the directory, and one on probation is retried at once, keeping
    /// its retry's length; a directory that leaves the chain is forgotten.
    /// </summary>
    internal DirectoryWatch After( DirectoryWatchEvent change, long now, long frequency ) => (this, change) switch
    {
        (UnwatchedDirectory, DirectoryWatchEvent.WatchSucceeded succeeded ) => new Watching( succeeded.Watcher ),
        (Retrying retrying, DirectoryWatchEvent.WatchSucceeded succeeded ) =>
            new Probation( succeeded.Watcher, now + ProbationSeconds * frequency, retrying.Seconds ),
        (UnwatchedDirectory or Retrying, DirectoryWatchEvent.WatchFailed ) => RetryLater( now, frequency ),
        (_, DirectoryWatchEvent.AsyncError ) => RetryLater( now, frequency ),
        (Watching, DirectoryWatchEvent.StructureChanged ) => Unwatched,
        (Probation probation, DirectoryWatchEvent.StructureChanged ) => new Retrying( now, probation.Seconds ),
        (_, DirectoryWatchEvent.Departed ) => Unwatched,
        (Probation probation, DirectoryWatchEvent.Elapsed ) when now >= probation.Until => new Watching( probation.Current ),
        _ => this
    };

    /// <summary>The retry after a failure: a second the first time, then twice the last retry's wait, up to the longest.</summary>
    private Retrying RetryLater( long now, long frequency )
    {
        var seconds = this switch
        {
            Retrying retrying => SecondsAfter( retrying.Seconds ),
            Probation probation => SecondsAfter( probation.Seconds ),
            UnwatchedDirectory or Watching => ( int ) RetryWaits.First.TotalSeconds
        };

        return new( now + seconds * frequency, seconds );
    }

    private static int SecondsAfter( int seconds ) => ( int ) RetryWaits.After( TimeSpan.FromSeconds( seconds ) ).TotalSeconds;

    private sealed record UnwatchedDirectory : DirectoryWatch;

    /// <summary>Watched through <paramref name="Current"/>, and trusted.</summary>
    internal sealed record Watching( FileSystemWatcher Current ) : DirectoryWatch;

    /// <summary>Not watched since a failure; tried again at <paramref name="Due"/>, after a wait of <paramref name="Seconds"/>.</summary>
    internal sealed record Retrying( long Due, int Seconds ) : DirectoryWatch;

    /// <summary>
    /// Watched again through <paramref name="Current"/> after a retry of <paramref name="Seconds"/>, and trusted once quiet until
    /// <paramref name="Until"/>: Linux can report a failed watch only after its events were enabled.
    /// </summary>
    internal sealed record Probation( FileSystemWatcher Current, long Until, int Seconds ) : DirectoryWatch;
}

/// <summary>What happens to one directory of a watched chain; <see cref="DirectoryWatch.After"/> says where each leads.</summary>
internal abstract record DirectoryWatchEvent
{
    internal static readonly DirectoryWatchEvent Failed = new WatchFailed( );

    internal static readonly DirectoryWatchEvent Error = new AsyncError( );

    internal static readonly DirectoryWatchEvent Restructured = new StructureChanged( );

    internal static readonly DirectoryWatchEvent Left = new Departed( );

    internal static readonly DirectoryWatchEvent Turn = new Elapsed( );

    private DirectoryWatchEvent( )
    {
    }

    /// <summary>The directory could be listed, and <paramref name="Watcher"/> now raises its events.</summary>
    internal sealed record WatchSucceeded( FileSystemWatcher Watcher ) : DirectoryWatchEvent;

    /// <summary>Watching the directory failed: it could not be listed, or the system refused another watch.</summary>
    internal sealed record WatchFailed : DirectoryWatchEvent;

    /// <summary>The directory's watcher reported an error after its events were enabled; it is dropped.</summary>
    internal sealed record AsyncError : DirectoryWatchEvent;

    /// <summary>A directory or a link in the chain was renamed, created or removed, so every watcher is dropped and the chain watched again.</summary>
    internal sealed record StructureChanged : DirectoryWatchEvent;

    /// <summary>
    /// The directory is no longer in the chain above any watched file, as a link's old target is not. Its report is then withdrawn as a
    /// recovery, and a failure after it rejoins the chain is a new one, reported again.
    /// </summary>
    internal sealed record Departed : DirectoryWatchEvent;

    /// <summary>The worker's turn: a probation that has ended trusts its watch.</summary>
    internal sealed record Elapsed : DirectoryWatchEvent;
}
