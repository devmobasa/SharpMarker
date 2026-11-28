using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator.Tests;

/// <summary>Where each event leads what the Diagnostics page has read, from each of its states; nothing else changes it.</summary>
public sealed class DiagnosticsReportStateTests
{
    private const string Commands = DiagnosticsNames.CommandsKey;

    private const string Performance = DiagnosticsNames.PerformanceKey;

    [Fact]
    public void EachEventLeadsFromEachStateWhereTheTableSays( )
    {
        using var stop = new CancellationTokenSource( );
        using var next = new CancellationTokenSource( );
        using var older = new CancellationTokenSource( );
        var report = DiagnosticsSamples.Report( );
        var fresh = report with { Generated = report.Generated.AddMinutes( 1 ) };
        var frames = new FramePerformance( [new( 0, 2, 3, 4 )], 16.67, 100, 80 );
        var emptied = new ReceivedCommandsReport( ReceivedCommandsState.Available, [] );
        var kept = new DiagnosticsReportState.Shown( report, 1 );
        var keptWithFrames = new DiagnosticsReportState.Shown( report with { Performance = frames }, 1 );
        var keptCleared = new DiagnosticsReportState.Shown( report with { CommandsReceived = emptied }, 1 );
        DiagnosticsReportState unread = new DiagnosticsReportState.Unread( null );
        DiagnosticsReportState waiting = new DiagnosticsReportState.Unread( Commands );
        DiagnosticsReportState loading = Loading( stop, null, null );
        DiagnosticsReportState loadingWaiting = Loading( stop, null, Commands );
        DiagnosticsReportState refreshing = Loading( stop, kept, null );
        DiagnosticsReportEvent[] events =
        [
            new DiagnosticsReportEvent.LoadStarted( next, 3 ),
            new DiagnosticsReportEvent.LoadFinished( stop, fresh ),
            new DiagnosticsReportEvent.LoadFinished( stop, null ),
            new DiagnosticsReportEvent.LoadFinished( older, fresh ),
            new DiagnosticsReportEvent.RevealAsked( Performance ),
            new DiagnosticsReportEvent.PerformanceRead( frames ),
            new DiagnosticsReportEvent.CommandsCleared( 1, emptied ),
            new DiagnosticsReportEvent.CommandsCleared( 0, emptied )
        ];

        // Each row lists the state each event above leads to, in the same order: a read that finishes without a report drops the reveal
        // waiting for it, only the read in flight finishes, and a cleared history lands only on the report of the read it was asked on.
        (DiagnosticsReportState From, DiagnosticsReportState[] To)[] table =
        [
            (unread, [Started( next, null, null ), unread, unread, unread, Unread( Performance ), unread, unread, unread]),
            (waiting, [Started( next, null, Commands ), waiting, waiting, waiting, Unread( Performance ), waiting, waiting, waiting]),
            (loading, [Started( next, null, null ), Shown( fresh ), unread, loading, Loading( stop, null, Performance ), loading, loading, loading]),
            (loadingWaiting, [Started( next, null, Commands ), Shown( fresh ), unread, loadingWaiting, Loading( stop, null, Performance ),
                loadingWaiting, loadingWaiting, loadingWaiting]),
            (refreshing, [Started( next, kept, null ), Shown( fresh ), kept, refreshing, refreshing, Loading( stop, keptWithFrames, null ),
                Loading( stop, keptCleared, null ), refreshing]),
            (kept, [Started( next, kept, null ), kept, kept, kept, kept, keptWithFrames, keptCleared, kept])
        ];

        foreach ( var (from, expected) in table )
        {
            Assert.Equal( events.Length, expected.Length );
            for ( var index = 0; index < events.Length; index++ )
            {
                var after = from.After( events[index] );
                Assert.True( Equals( expected[index], after ), $"{from} after {events[index]}: expected {expected[index]}, got {after}" );
            }
        }
    }

    [Fact]
    public void ShowingThePageReadsWhenNoReportShowsAndNoReadIsLive( )
    {
        using var live = new CancellationTokenSource( );
        using var cancelled = new CancellationTokenSource( );
        cancelled.Cancel( );
        var shown = new DiagnosticsReportState.Shown( DiagnosticsSamples.Report( ), 1 );

        Assert.True( new DiagnosticsReportState.Unread( null ).IsUnread );
        Assert.True( Loading( cancelled, null, null ).IsUnread );
        Assert.False( Loading( live, null, null ).IsUnread );
        Assert.False( Loading( cancelled, shown, null ).IsUnread );
        Assert.False( shown.IsUnread );
    }

    /// <summary>The read in flight in the table: the second.</summary>
    private static DiagnosticsReportState Loading( CancellationTokenSource stop, DiagnosticsReportState.Shown? kept, string? reveal ) =>
        new DiagnosticsReportState.Loading( stop, 2, kept, reveal );

    /// <summary>The read the table starts: the third.</summary>
    private static DiagnosticsReportState Started( CancellationTokenSource stop, DiagnosticsReportState.Shown? kept, string? reveal ) =>
        new DiagnosticsReportState.Loading( stop, 3, kept, reveal );

    /// <summary>A report the read in flight brought.</summary>
    private static DiagnosticsReportState Shown( DoctorReport report ) => new DiagnosticsReportState.Shown( report, 2 );

    private static DiagnosticsReportState Unread( string reveal ) => new DiagnosticsReportState.Unread( reveal );
}
