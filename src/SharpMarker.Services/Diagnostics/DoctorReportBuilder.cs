using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Services.Integration;

namespace SharpMarker.Services.Diagnostics;

/// <summary>
/// Asks every question at once and waits for each at most <c>timeout</c>, so one slow helper or bus cannot hold the report. A question
/// that fails or runs out of time is reported as such; the report itself always completes.
/// </summary>
public static class DoctorReportBuilder
{
    /// <summary>How long one question may take before the report says it did not answer.</summary>
    public static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds( 5 );

    public static async Task<DoctorReport> BuildAsync( DoctorBuild build, DoctorProbes probes, TimeProvider time, TimeSpan timeout,
        CancellationToken stop = default )
    {
        ArgumentNullException.ThrowIfNull( probes );
        ArgumentNullException.ThrowIfNull( time );

        var commands = Ask( probes.CommandsReceived, time, DaemonCommandHistory.Deadline, stop,
            _ => new ReceivedCommandsReport( ReceivedCommandsState.Timeout, [] ) );
        var capture = ReadCaptureEnvironmentAsync( probes.Desktop, probes.Wayland, probes.Portals, time, timeout, stop );
        var tools = AskTools( probes.Tools, time, timeout, stop );
        var tray = Ask( probes.Tray, time, timeout, stop, detail => new DoctorTray( DoctorReach.Failed, null, detail ) );
        var daemon = Ask( probes.Daemon, time, timeout, stop, _ => new DoctorDaemon( false, null, null ) );
        var service = Ask( probes.Service, time, timeout, stop, Unanswered );
        var hyprland = Ask( probes.HyprlandKeys, time, timeout, stop, detail => new DoctorHyprlandKeys( DoctorHyprlandState.Unavailable, detail, [] ) );
        var paths = Ask( probes.Paths, time, timeout, stop, _ => [] );
        var recordings = Ask( probes.UnfinishedRecordings, time, timeout, stop, _ => [] );
        var language = Ask( probes.Language, time, timeout, stop,
            _ => new DoctorLanguage( UiLanguageNames.English, UiLanguageNames.Automatic, null, null ) );

        var commandAnswer = await commands.ConfigureAwait( false );
        var (desktop, wayland, portals) = await capture.ConfigureAwait( false );
        var toolsAnswer = await tools.ConfigureAwait( false );
        var trayAnswer = await tray.ConfigureAwait( false );
        var daemonAnswer = await daemon.ConfigureAwait( false );
        var serviceAnswer = await service.ConfigureAwait( false );
        var hyprlandAnswer = await hyprland.ConfigureAwait( false );
        var pathsAnswer = await paths.ConfigureAwait( false );
        var languageAnswer = await language.ConfigureAwait( false );

        return new( DoctorReport.CurrentSchema, time.GetUtcNow( ), build, desktop, wayland, portals, toolsAnswer,
            new( trayAnswer, daemonAnswer, serviceAnswer ), hyprlandAnswer, pathsAnswer, languageAnswer )
        {
            CommandsReceived = commandAnswer with { Performance = null },
            Performance = commandAnswer.Performance ?? FramePerformance.Unsupported,
            UnfinishedRecordings = await recordings.ConfigureAwait( false )
        };
    }

    public static async Task<(DoctorDesktop Desktop, DoctorWayland Wayland, DoctorPortals Portals)> ReadCaptureEnvironmentAsync(
        Func<CancellationToken, Task<DoctorDesktop>> desktop, Func<CancellationToken, Task<DoctorWayland>> wayland,
        Func<CancellationToken, Task<DoctorPortals>> portals, TimeProvider time, TimeSpan timeout, CancellationToken stop )
    {
        var desktopAnswer = Ask( desktop, time, timeout, stop, _ => new DoctorDesktop( null, null, null, null ) );
        var waylandAnswer = Ask( wayland, time, timeout, stop, detail => new DoctorWayland( DoctorReach.Failed, detail, [] ) );
        var portalsAnswer = Ask( portals, time, timeout, stop, detail => new DoctorPortals( DoctorReach.Failed, detail, [] ) );

        return (await desktopAnswer.ConfigureAwait( false ), await waylandAnswer.ConfigureAwait( false ), await portalsAnswer.ConfigureAwait( false ));
    }

    private static async Task<ImmutableArray<DoctorTool>> AskTools( ImmutableArray<DoctorToolProbe> probes, TimeProvider time, TimeSpan timeout,
        CancellationToken stop )
    {
        var answers = probes.Select( tool => Ask( tool.Read, time, timeout, stop, detail => Unanswered( tool, detail ) ) );

        return [.. await Task.WhenAll( answers ).ConfigureAwait( false )];
    }

    /// <summary>
    /// Runs one question off the caller's thread. Cancelling the whole report still cancels; any other failure, the timeout included,
    /// becomes that question's answer.
    /// </summary>
    private static async Task<T> Ask<T>( Func<CancellationToken, Task<T>> probe, TimeProvider time, TimeSpan timeout, CancellationToken stop,
        Func<string, T> unanswered )
    {
        using var timeoutSource = new CancellationTokenSource( timeout, time );
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( stop, timeoutSource.Token );

        try
        {
            return await Task
                .Run( ( ) => probe( deadline.Token ), deadline.Token )
                .WaitAsync( timeout, time, stop )
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( !stop.IsCancellationRequested && !FailureCause.IsOutOfMemory( error ) )
        {
            return unanswered( error is OperationCanceledException ? new TimeoutException( ).Message : error.Message );
        }
    }

    private static DoctorTool Unanswered( DoctorToolProbe tool, string detail ) =>
        new( tool.Name, DoctorToolState.Failed, null, [], [], tool.Features, detail );

    /// <summary>A service question that did not answer reports nothing installed, with the reason beside the systemd rows.</summary>
    private static DoctorService Unanswered( string detail ) => new( SetupFileState.NotInstalled, SetupFileState.NotInstalled, null, null, detail );
}
