using System.Collections.Immutable;
using System.Net.Sockets;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Recording;

/// <summary>What became of a take: where it was saved, if anywhere, and what to tell.</summary>
public sealed record RecordingSaved( string? Path, WorkerNotice Notice );

/// <summary>
/// Records the real screen through GPU Screen Recorder, an optional program, as <c>ffmpeg</c> is for replays. A take is written to a private folder as
/// Matroska, which keeps what was written if anything dies, and only becomes an MP4 in the screenshot folder when it stops. It is separate from replay on
/// purpose: replay redraws history and can cover it, while this keeps the pixels that were on screen.
/// </summary>
/// <param name="find">Lists the take folders under <paramref name="root"/>; a test can start a take while a leftover scan lists them.</param>
public sealed partial class ScreenRecording( string root, IProcessRunner runner, string recorder = ScreenRecording.Recorder,
    string muxer = ScreenRecording.Muxer, CaptureFileSaver? saver = null, Func<string, ImmutableArray<RecordingTake>>? find = null )
{
    internal const string Recorder = "gpu-screen-recorder";

    private readonly Func<string, ImmutableArray<RecordingTake>> _find = find ?? RecordingTake.Find;

    internal const string Muxer = "ffmpeg";

    private const int FramesPerSecond = 30;

    private const int MostErrorCharacters = 200;

    private const int MostReplyBytes = 1024;

    /// <summary>What the recorder ends with when the desktop's screen chooser is closed without a choice.</summary>
    private const int ChooserClosedExitCode = 60;

    /// <summary>Asks the recorder to finish: one line of JSON on the socket it listens on, answered once the file is saved.</summary>
    private const string StopRequest = "{\"id\":1,\"name\":\"stop\"}\n";

    private static readonly TimeSpan FirstFramePoll = TimeSpan.FromMilliseconds( 100 );

    private static readonly TimeSpan StopDeadline = TimeSpan.FromSeconds( 30 );

    /// <summary>How long a recorder that has answered has to end.</summary>
    private static readonly TimeSpan ExitDeadline = TimeSpan.FromSeconds( 5 );

    private static readonly TimeSpan LeftoverDeadline = TimeSpan.FromSeconds( 5 );

    private readonly TimeSpan _leftoverDeadline = LeftoverDeadline;

    internal ScreenRecording( string root, IProcessRunner runner, string recorder, string muxer, TimeSpan leftoverDeadline )
        : this( root, runner, recorder, muxer ) =>
        _leftoverDeadline = leftoverDeadline;

    /// <summary>How long a closing app gives the recorder to finish.</summary>
    private static readonly TimeSpan ShutdownDeadline = TimeSpan.FromSeconds( 5 );

    private static readonly TimeSpan MuxDeadline = TimeSpan.FromMinutes( 10 );

    /// <summary>What came of asking a recorder to stop: it finished, nothing is listening any more, or something is there and said nothing.</summary>
    private enum StopReply
    {
        Answered, Gone, Silent
    }

    /// <summary>
    /// The recorder's command line. Portal capture asks which screen to record each time, unless told to remember, and it never falls back to the CPU.
    /// </summary>
    internal IReadOnlyList<string> Arguments( RecordingTake take, bool rememberScreen )
    {
        var rate = FramesPerSecond.ToString( System.Globalization.CultureInfo.InvariantCulture );

        // The recorder saves a token even when told not to use one, so one that should be forgotten goes with its take.
        var token = rememberScreen ? Path.Combine( root, RecordingTake.PortalTokenFile ) : take.PortalToken;

        return
        [
            "-w", "portal", "-portal-session-token-filepath", token,
            "-restore-portal-session", rememberScreen ? "yes" : "no",
            "-cursor", "no",
            "-f", rate, "-fm", "vfr", "-k", "h264", "-encoder", "gpu", "-fallback-cpu-encoding", "no", "-c", "mkv",
            "-write-first-frame-ts", "yes", "-ipc", take.Socket, "-o", take.Video
        ];
    }

    /// <summary>
    /// Starts a take and waits for its first frame, which may be minutes while the desktop asks which screen. <paramref name="ended"/> runs if the recorder
    /// stops by itself afterwards, so a crash or a lost screen ends the recording rather than leaving it looking alive.
    /// </summary>
    /// <exception cref="InvalidOperationException">A take is already starting, running or ending; the overlay's own phase never asks for a second.</exception>
    public async Task<WorkerNotice?> StartAsync( bool rememberScreen, Action ended, CancellationToken stop, AcquisitionLifecycle? lifecycle = null )
    {
        var starting = new TakePhase.Starting( RecordingTake.For( root ) );
        if ( !TryMove( TakePhase.Idle.Instance, starting ) )
        {
            throw new InvalidOperationException( "A take is already under way." );
        }

        try
        {
            if ( lifecycle is not null )
            {
                await lifecycle
                    .InteractiveRequested( stop )
                    .ConfigureAwait( false );
            }

            starting.Take.MakeFolder( );

            return await BeginTakeAsync( starting, rememberScreen, ended, stop )
                .ConfigureAwait( false );
        }
        finally
        {
            // A start that did not reach Running leaves nothing to stop.
            TryMove( starting, TakePhase.Idle.Instance );
        }
    }

    private async Task<WorkerNotice?> BeginTakeAsync( TakePhase.Starting starting, bool rememberScreen, Action ended, CancellationToken stop )
    {
        var take = starting.Take;
        if ( !rememberScreen )
        {
            // Turning the setting on later should ask once, rather than take a choice made long ago.
            File.Delete( Path.Combine( root, RecordingTake.PortalTokenFile ) );
        }

        var kill = new CancellationTokenSource( );
        var running = runner.RunAsync( recorder, Arguments( take, rememberScreen ),
            new( Timeout.InfiniteTimeSpan, Lifetime: ChildLifetime.SurviveParent ), cancellationToken: kill.Token );
        var failure = await FirstFrameAsync( take, running, stop )
            .ConfigureAwait( false );

        if ( failure is not null || stop.IsCancellationRequested )
        {
            await kill
                .CancelAsync( )
                .ConfigureAwait( false );

            await running.ConfigureAwait( false );
            take.Delete( );
            kill.Dispose( );

            return failure;
        }

        // Only this start leaves Starting, so the move cannot be lost; the take stays marked as under way throughout.
        TryMove( starting, new TakePhase.Running( take, running, kill ) );
        _ = running.ContinueWith( _ => ended( ), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default );

        return null;
    }

    private static async Task<WorkerNotice?> FirstFrameAsync( RecordingTake take, Task<ProcessResult> running, CancellationToken stop )
    {
        while ( !File.Exists( take.FirstFrame ) && !stop.IsCancellationRequested )
        {
            if ( running.IsCompleted )
            {
                return StartFailure( await running.ConfigureAwait( false ) );
            }

            await Task
                .Delay( FirstFramePoll, CancellationToken.None )
                .ConfigureAwait( false );
        }

        return null;
    }

    private static WorkerNotice StartFailure( ProcessResult result )
    {
        if ( result.Failure == ProcessFailure.Start )
        {
            return new FixedWorkerNotice( WorkerNoticeId.RecorderMissing );
        }

        if ( result.ExitCode == ChooserClosedExitCode )
        {
            return new FixedWorkerNotice( WorkerNoticeId.RecordingCancelled );
        }

        return new RecordingFailedNotice( LastLine( result ) );
    }

    private static string LastLine( ProcessResult result )
    {
        var line = result
            .Error.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries )
            .LastOrDefault( ) ?? result.ExitCode.ToString( System.Globalization.CultureInfo.InvariantCulture );

        return line[..Math.Min( line.Length, MostErrorCharacters )];
    }

    /// <summary>Asks the recorder to finish its file, and only if it will not, kills it; what it wrote stays either way. Then saves the take.</summary>
    public async Task<RecordingSaved> StopAsync( CaptureConfig capture, CancellationToken stop )
    {
        if ( await ClaimAsync( ).ConfigureAwait( false ) is not { } claim )
        {
            return new( null, new FixedWorkerNotice( WorkerNoticeId.RecordingFinishedEmpty ) );
        }

        var running = claim.Phase.From;
        try
        {
            await EndRecorderAsync( running.Take, running.Recorder, running.Kill, StopDeadline, stop )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
        {
            // Whoever stopped no longer waits, and nothing else would end the recorder: it ends now, and its take is kept to be offered.
            await KillAsync( claim, running )
                .ConfigureAwait( false );

            throw;
        }
        catch
        {
            // The recorder may still run, so it stays claimable: shutdown or abandon still ends it.
            Finish( claim, running );

            throw;
        }

        // The take is held before the phase lets it go, so no leftover scan in between can offer it, or a discard delete it, while it is saved.
        running.Kill.Dispose( );
        TryHold( running.Take );
        Finish( claim, TakePhase.Idle.Instance );

        return await SaveHeldAsync( running.Take, capture, stop )
            .ConfigureAwait( false );
    }

    /// <summary>Ends a claimed recorder at once and frees the phase; what it wrote stays as a take for the next offer.</summary>
    private async Task KillAsync( Claim claim, TakePhase.Running running )
    {
        try
        {
            await running
                .Kill.CancelAsync( )
                .ConfigureAwait( false );

            await running.Recorder.ConfigureAwait( false );
            running.Kill.Dispose( );
        }
        finally
        {
            Finish( claim, TakePhase.Idle.Instance );
        }
    }

    /// <summary>Asks the recorder to finish its file and waits for its answer. False when it cannot be reached or does not answer in time.</summary>
    private static async Task<StopReply> AskToStopAsync( RecordingTake take, TimeSpan deadline, CancellationToken stop )
    {
        using var expiry = CancellationTokenSource.CreateLinkedTokenSource( stop );
        expiry.CancelAfter( deadline );
        using var socket = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        try
        {
            await socket
                .ConnectAsync( new UnixDomainSocketEndPoint( take.Socket ), expiry.Token )
                .ConfigureAwait( false );

            await socket
                .SendAsync( Encoding.ASCII.GetBytes( StopRequest ), SocketFlags.None, expiry.Token )
                .ConfigureAwait( false );

            var answer = await socket
                .ReceiveAsync( new byte[MostReplyBytes], SocketFlags.None, expiry.Token )
                .ConfigureAwait( false );

            return answer > 0 ? StopReply.Answered : StopReply.Gone;
        }
        catch ( SocketException )
        {
            return StopReply.Gone;
        }
        catch ( ArgumentOutOfRangeException )
        {
            // A take folder too deep for a socket address, as in a long state folder, cannot be reached: the recorder is ended instead.
            return StopReply.Gone;
        }
        catch ( OperationCanceledException ) when ( !stop.IsCancellationRequested )
        {
            return StopReply.Silent;
        }
    }

    /// <summary>Asks the recorder to finish, and ends it if it says nothing or does not go.</summary>
    private static async Task EndRecorderAsync( RecordingTake take, Task<ProcessResult> running, CancellationTokenSource kill, TimeSpan deadline,
        CancellationToken stop )
    {
        var reply = await AskToStopAsync( take, deadline, stop )
            .ConfigureAwait( false );

        if ( reply != StopReply.Answered || await Task.WhenAny( running, Task.Delay( ExitDeadline, stop ) ).ConfigureAwait( false ) != running )
        {
            await kill
                .CancelAsync( )
                .ConfigureAwait( false );
        }

        await running.ConfigureAwait( false );

        // A stop given up on while the recorder was let go is still a stop given up on: its take is kept to be offered.
        stop.ThrowIfCancellationRequested( );
    }

    /// <summary>The app is closing, and the recorder must not go on without it. There is no time to save, so the take stays for the next start.</summary>
    public async Task EndForShutdownAsync( )
    {
        if ( await ClaimAsync( ).ConfigureAwait( false ) is not { } claim )
        {
            return;
        }

        var running = claim.Phase.From;
        try
        {
            await EndRecorderAsync( running.Take, running.Recorder, running.Kill, ShutdownDeadline, CancellationToken.None )
                .ConfigureAwait( false );

            running.Kill.Dispose( );
        }
        finally
        {
            Finish( claim, TakePhase.Idle.Instance );
        }
    }

    /// <summary>Ends a take nobody will finish, as when the start was given up on, and deletes what it wrote. It does nothing with no take running.</summary>
    public async Task AbandonAsync( )
    {
        if ( await ClaimAsync( ).ConfigureAwait( false ) is not { } claim )
        {
            return;
        }

        var running = claim.Phase.From;
        try
        {
            await running
                .Kill.CancelAsync( )
                .ConfigureAwait( false );

            await running.Recorder.ConfigureAwait( false );
            running.Take.Delete( );
            running.Kill.Dispose( );
        }
        finally
        {
            Finish( claim, TakePhase.Idle.Instance );
        }
    }

    /// <summary>Copies the streams into an MP4 without encoding again. If that fails the Matroska file goes to the folder: a take must not be lost.</summary>
    private async Task<RecordingSaved> SaveAsync( RecordingTake take, CaptureConfig capture, CancellationToken stop )
    {
        if ( !take.HasVideo )
        {
            take.Delete( );

            return new( null, new FixedWorkerNotice( WorkerNoticeId.RecordingFinishedEmpty ) );
        }

        var directory = CaptureFileSaver.PrepareDirectory( capture.ScreenshotDirectory );
        string[] copy =
        [
            "-nostdin", "-hide_banner", "-loglevel", "error", "-y", "-i", take.Video, "-map", "0", "-c", "copy", "-movflags", "+faststart", take.Muxed
        ];

        var muxed = await runner
            .RunAsync( muxer, copy, new( MuxDeadline, Lifetime: ChildLifetime.Owned ), cancellationToken: stop )
            .ConfigureAwait( false );

        // Nobody waits any more to hear where the recording went: the take stays to be offered rather than publishing its Matroska file unsaid.
        stop.ThrowIfCancellationRequested( );

        var (file, suffix) = muxed.Success ? (take.Muxed, TokenNames.Mp4) : (take.Video, LocalNames.Matroska);
        var name = new CaptureName( LocalNames.RecordingName, LocalNames.RecordingName, LocalNames.RecordingName );
        var unconfirmed = new FixedWorkerNotice( WorkerNoticeId.RecordingSavedUnconfirmed );
        var recorded = take.Inspect( );
        var started = (recorded?.Started ?? recorded?.Modified ?? DateTimeOffset.Now).ToLocalTime( );
        var saved = (saver ?? new( )).Publish( directory, capture.PdfFilenameTemplate, name, suffix, file, started, unconfirmed, stop );

        return saved switch
        {
            CaptureFileResult.NotPublished failed => new( null, failed.Failure ),
            CaptureFileResult.Published or CaptureFileResult.PublishedUnconfirmed => Published( take, saved ),
            null => throw new InvalidOperationException( )
        };
    }

    /// <summary>
    /// The take once its file is published. With the folder confirmed on disk it goes. Without, a take that still holds its Matroska file,
    /// as one does that was muxed or copied to another filesystem, is kept to be offered again, as a second copy is worth more than a
    /// recording lost to a disk in trouble; a take whose only file was moved away is empty and goes.
    /// </summary>
    private static RecordingSaved Published( RecordingTake take, CaptureFileResult saved )
    {
        (string Path, WorkerNotice? Warning) publication = saved switch
        {
            CaptureFileResult.Published confirmed => (confirmed.Path, null),
            CaptureFileResult.PublishedUnconfirmed warning => (warning.Path, warning.Warning),
            CaptureFileResult.NotPublished or null => throw new InvalidOperationException( )
        };

        if ( publication.Warning is { } notice )
        {
            if ( take.HasVideo )
            {
                return new( publication.Path, new FixedWorkerNotice( WorkerNoticeId.RecordingSavedUnconfirmedCopyKept ) );
            }

            take.Delete( );

            return new( publication.Path, notice );
        }

        take.Delete( );

        return new( publication.Path, new CaptureSavedNotice( Path.GetFileName( publication.Path ) ) );
    }
}

file static class LocalNames
{
    internal const string Matroska = "mkv";

    internal const string RecordingName = "Recording";
}
