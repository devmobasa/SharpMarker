using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

/// <summary>Where each event leads one directory of a watched chain, from each of its states, on a clock of a thousand ticks a second.</summary>
public sealed class DirectoryWatchTests
{
    private const long Now = 1000;

    private const long Frequency = 1000;

    [Fact]
    public void EachEventLeadsFromEachStateWhereTheTableSays( )
    {
        using var current = new FileSystemWatcher( );
        using var offered = new FileSystemWatcher( );
        var unwatched = DirectoryWatch.Unwatched;
        DirectoryWatch watching = new DirectoryWatch.Watching( current );
        DirectoryWatch retrying = new DirectoryWatch.Retrying( 900, 2 );
        DirectoryWatch longest = new DirectoryWatch.Retrying( 900, 30 );
        DirectoryWatch probation = new DirectoryWatch.Probation( current, 3000, 2 );
        DirectoryWatch ended = new DirectoryWatch.Probation( current, Now, 2 );
        DirectoryWatchEvent[] events =
        [
            new DirectoryWatchEvent.WatchSucceeded( offered ),
            DirectoryWatchEvent.Failed,
            DirectoryWatchEvent.Error,
            DirectoryWatchEvent.Restructured,
            DirectoryWatchEvent.Left,
            DirectoryWatchEvent.Turn
        ];

        // Each row lists the state each event above leads to, in the same order: a watch after a failure goes on probation; every failure
        // waits for a retry twice as long as the last, up to thirty seconds; a structure change unwatches a directory, and one on probation
        // is retried at once without its probation end; leaving the chain forgets; a turn ends only a probation whose end has come.
        (DirectoryWatch From, DirectoryWatch[] To)[] table =
        [
            (unwatched, [Watching( offered ), Retrying( 1 ), Retrying( 1 ), unwatched, unwatched, unwatched]),
            (watching, [watching, watching, Retrying( 1 ), unwatched, unwatched, watching]),
            (retrying, [Probation( offered, 2 ), Retrying( 4 ), Retrying( 4 ), retrying, unwatched, retrying]),
            (longest, [Probation( offered, 30 ), Retrying( 30 ), Retrying( 30 ), longest, unwatched, longest]),
            (probation, [probation, probation, Retrying( 4 ), new DirectoryWatch.Retrying( Now, 2 ), unwatched, probation]),
            (ended, [ended, ended, Retrying( 4 ), new DirectoryWatch.Retrying( Now, 2 ), unwatched, Watching( current )])
        ];

        foreach ( var (from, expected) in table )
        {
            Assert.Equal( events.Length, expected.Length );
            for ( var index = 0; index < events.Length; index++ )
            {
                var after = from.After( events[index], Now, Frequency );
                Assert.True( Equals( expected[index], after ), $"{from} after {events[index]}: expected {expected[index]}, got {after}" );
            }
        }
    }

    /// <summary>Only a failure or a probation counts as lost and sets a deadline; a directory with no state or a due retry is watched.</summary>
    [Fact]
    public void EachStateReadsAsLostDueAndWatchedAsTheTableSays( )
    {
        using var current = new FileSystemWatcher( );
        (DirectoryWatch Watch, bool Lost, long? Deadline, bool Due, FileSystemWatcher? Watcher)[] table =
        [
            (DirectoryWatch.Unwatched, false, null, true, null),
            (new DirectoryWatch.Watching( current ), false, null, false, current),
            (new DirectoryWatch.Retrying( Now, 1 ), true, Now, true, null),
            (new DirectoryWatch.Retrying( Now + 1, 1 ), true, Now + 1, false, null),
            (new DirectoryWatch.Probation( current, 3000, 1 ), true, 3000, false, current)
        ];

        foreach ( var (watch, lost, deadline, due, watcher) in table )
        {
            Assert.Equal( lost, watch.IsLost );
            Assert.Equal( deadline, watch.NextDeadline );
            Assert.Equal( due, watch.IsDueForWatch( Now ) );
            Assert.Same( watcher, watch.Watcher );
        }
    }

    private static DirectoryWatch Watching( FileSystemWatcher watcher ) => new DirectoryWatch.Watching( watcher );

    /// <summary>A retry of <paramref name="seconds"/> from now.</summary>
    private static DirectoryWatch Retrying( int seconds ) => new DirectoryWatch.Retrying( Now + seconds * Frequency, seconds );

    /// <summary>A probation of five seconds from now, after a retry of <paramref name="seconds"/>.</summary>
    private static DirectoryWatch Probation( FileSystemWatcher watcher, int seconds ) => new DirectoryWatch.Probation( watcher, Now + 5 * Frequency, seconds );
}
