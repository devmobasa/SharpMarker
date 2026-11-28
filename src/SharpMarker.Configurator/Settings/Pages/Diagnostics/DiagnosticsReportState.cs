using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator;

/// <summary>
/// What the Diagnostics page has read: nothing yet, a read in flight, or a report. A read in flight keeps the report shown before it. A
/// reveal asked for while there is no report waits for the next read and goes with it: a read that brings a report reveals it, and one that
/// brings none, fails or is cancelled drops it, so a later read never scrolls to a row asked for long before. Each report remembers the read
/// that brought it, which a performance reading keeps, so what Clear asked for still applies to the report it was asked on.
/// <see cref="After"/> is the only way to another state.
/// </summary>
internal abstract record DiagnosticsReportState
{
    private DiagnosticsReportState( )
    {
    }

    /// <summary>Nothing is shown and no read is live; <paramref name="Reveal"/> waits for the next read.</summary>
    internal sealed record Unread( string? Reveal ) : DiagnosticsReportState;

    /// <summary>
    /// The read numbered <paramref name="Read"/> in flight, which <paramref name="Stop"/> cancels, with the report shown before it
    /// (<paramref name="Kept"/>) and the reveal that waits for it.
    /// </summary>
    internal sealed record Loading( CancellationTokenSource Stop, int Read, Shown? Kept, string? Reveal ) : DiagnosticsReportState;

    /// <summary>A report, shown, brought by the read numbered <paramref name="Read"/>.</summary>
    internal sealed record Shown( DoctorReport Report, int Read ) : DiagnosticsReportState;

    /// <summary>The report shown and the read that brought it, if any.</summary>
    internal Shown? Showing => this switch
    {
        Shown shown => shown,
        Loading loading => loading.Kept,
        _ => null
    };

    /// <summary>The report the page shows, if any.</summary>
    internal DoctorReport? ShownReport => Showing?.Report;

    /// <summary>The reveal that waits for a report, if any.</summary>
    internal string? PendingReveal => this switch
    {
        Unread unread => unread.Reveal,
        Loading loading => loading.Reveal,
        _ => null
    };

    /// <summary>Whether showing the page reads: it shows no report and no read is live, as after a read that leaving the page cancelled.</summary>
    internal bool IsUnread => this is Unread or Loading { Kept: null, Stop.IsCancellationRequested: true };

    /// <summary>
    /// The state an event leads to. A read starts from any state and replaces the one before. Only the newest read finishes: with a report it
    /// shows it, and without one the page keeps what it showed before. A reveal waits only while there is no report to reveal on. A
    /// performance reading changes the shown report in place, and a cleared history changes it only while it is the report Clear was asked on.
    /// </summary>
    internal DiagnosticsReportState After( DiagnosticsReportEvent change ) => (this, change) switch
    {
        (_, DiagnosticsReportEvent.LoadStarted started ) => new Loading( started.Stop, started.Read, Showing, PendingReveal ),
        (Loading loading, DiagnosticsReportEvent.LoadFinished finished ) when !ReferenceEquals( loading.Stop, finished.Stop ) => this,
        (Loading loading, DiagnosticsReportEvent.LoadFinished { Report: { } report } ) => new Shown( report, loading.Read ),
        (Loading { Kept: { } kept }, DiagnosticsReportEvent.LoadFinished ) => kept,
        (Loading, DiagnosticsReportEvent.LoadFinished ) => new Unread( null ),
        (Unread, DiagnosticsReportEvent.RevealAsked asked ) => new Unread( asked.Key ),
        (Loading { Kept: null } loading, DiagnosticsReportEvent.RevealAsked asked ) => loading with { Reveal = asked.Key },
        (Shown shown, DiagnosticsReportEvent.PerformanceRead read ) => WithPerformance( shown, read.Performance ),
        (Loading { Kept: { } kept } loading, DiagnosticsReportEvent.PerformanceRead read ) => loading with { Kept = WithPerformance( kept, read.Performance ) },
        (Shown shown, DiagnosticsReportEvent.CommandsCleared cleared ) when shown.Read == cleared.Read => WithCommands( shown, cleared.Commands ),
        (Loading { Kept: { } kept } loading, DiagnosticsReportEvent.CommandsCleared cleared ) when kept.Read == cleared.Read =>
            loading with { Kept = WithCommands( kept, cleared.Commands ) },
        _ => this
    };

    private static Shown WithPerformance( Shown shown, FramePerformance performance ) =>
        shown with { Report = shown.Report with { Performance = performance } };

    private static Shown WithCommands( Shown shown, ReceivedCommandsReport commands ) =>
        shown with { Report = shown.Report with { CommandsReceived = commands } };
}

/// <summary>What changes what the Diagnostics page has read; <see cref="DiagnosticsReportState.After"/> says where each leads.</summary>
internal abstract record DiagnosticsReportEvent
{
    private DiagnosticsReportEvent( )
    {
    }

    /// <summary>The read numbered <paramref name="Read"/> started, which <paramref name="Stop"/> cancels.</summary>
    internal sealed record LoadStarted( CancellationTokenSource Stop, int Read ) : DiagnosticsReportEvent;

    /// <summary>The read <paramref name="Stop"/> cancels has finished, with a report, or with none when it found none, failed or was cancelled.</summary>
    internal sealed record LoadFinished( CancellationTokenSource Stop, DoctorReport? Report ) : DiagnosticsReportEvent;

    /// <summary>A search result or a field target asked for a row of the report.</summary>
    internal sealed record RevealAsked( string Key ) : DiagnosticsReportEvent;

    /// <summary>The performance card read newer frame times for the shown report.</summary>
    internal sealed record PerformanceRead( FramePerformance Performance ) : DiagnosticsReportEvent;

    /// <summary>Clear, asked on the report of the read numbered <paramref name="Read"/>, emptied the received commands.</summary>
    internal sealed record CommandsCleared( int Read, ReceivedCommandsReport Commands ) : DiagnosticsReportEvent;
}
