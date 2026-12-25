using Avalonia;
using SharpMarker.Interaction;

namespace SharpMarker.Desktop;

internal sealed class SessionDiagnostics
{
    private readonly PreviewSession _session;

    private readonly TimeProvider _time;

    private CancellationTokenSource? _debugCopy;

    internal SessionDiagnostics( PreviewSession session, TimeProvider time )
    {
        ArgumentNullException.ThrowIfNull( session );
        ArgumentNullException.ThrowIfNull( time );

        _session = session;
        _time = time;
    }

    internal Func<string>? DiagnosticsRequested { get; set; }

    internal Func<string, CancellationToken, Task>? DebugTextRequested { get; set; }

    internal Task DebugInfoWork { get; private set; } = Task.CompletedTask;

    private PreviewSessionLinks Links => _session.Links;

    private float Scale => _session.Scale;

    internal void StartCopyDebugInfo( )
    {
        if ( !_session.CanRestoreOperations )
        {
            return;
        }

        if ( _debugCopy is not null )
        {
            _session.TellHostNotice( _session.Controller.UiText.AppNotices.DebugInfoAlreadyCollecting );

            return;
        }

        var controller = _session.Controller;
        var source = new CancellationTokenSource( );
        _debugCopy = source;
        DebugInfoWork = CopyDebugInfoAsync( controller, source );
    }

    private async Task CopyDebugInfoAsync( InteractionController controller, CancellationTokenSource source )
    {
        var notices = controller.UiText.AppNotices;
        var stop = source.Token;
        try
        {
            _session.TellHostNotice( notices.DebugInfoCollecting );
            if ( !IsDebugCopyCurrent( controller, source ) )
            {
                return;
            }

            var write = DebugTextRequested;
            if ( write is null )
            {
                throw new InvalidOperationException( "The debug text clipboard is unavailable." );
            }

            // Capture owner state and passive permission status; never request access or include profile/drawing contents.
            var report = DescribeDebugInfo( );
            await write( report, stop )
                .WaitAsync( TimeSpan.FromSeconds( DiagnosticTiming.ClipboardTimeoutSeconds ), _time, stop );

            if ( IsDebugCopyCurrent( controller, source ) )
            {
                _session.TellHostNotice( notices.DebugInfoCopied );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( IsDebugCopyCurrent( controller, source ) )
            {
                Links.Failures.Report( PreviewFailureNames.DebugInfo, error );
                _session.TellHostNotice( error is PreviewClipboardException clipboard
                    ? new FixedWorkerNotice( clipboard.Notice ).Format( controller.UiText )
                    : notices.DebugInfoNotCopied );
            }
        }
        finally
        {
            if ( ReferenceEquals( _debugCopy, source ) )
            {
                _debugCopy = null;
            }

            source.Dispose( );
        }
    }

    internal string DescribeDebugInfo( )
    {
        var avalonia = typeof( Application ).Assembly.GetName( ).Version;
        var context = DiagnosticsRequested?.Invoke( ) ?? "Rendering backend: unknown (no canvas attached)";

        string[] lines =
        [
            PreviewBuild.Identity,
            $"Avalonia: {avalonia}",
            $"Render scale: {Scale}",
            context,
            _session.ScreenCapture is not null || _session.HasDisplayCapture ? "Desktop acquisition: available" : "Desktop acquisition: unavailable",
            DescribeCapturePermission( ),
            DescribeScreenRecording( ),
            $"Recent failures: {Links.Failures.DescribeRecent( )}",
            $"Update checks: {Links.DescribeUpdateChecks( )}"
        ];

        return string.Join( Environment.NewLine, lines );
    }

    private string DescribeCapturePermission( )
    {
        if ( _session.ScreenCapture is null )
        {
            return "Screen Recording permission: unknown";
        }

        return _session.ScreenCapture.HasAccess ? "Screen Recording permission: granted" : "Screen Recording permission: not granted";
    }

    private string DescribeScreenRecording( ) => _session.Controller.State.Recording switch
    {
        RecordingPhase.Ready => "Screen recording: ready",
        RecordingPhase.Starting => "Screen recording: starting",
        RecordingPhase.Recording => "Screen recording: active",
        RecordingPhase.Finishing => "Screen recording: finishing",
        _ => "Screen recording: idle"
    };

    private bool IsDebugCopyCurrent( InteractionController controller, CancellationTokenSource source ) =>
        _session.CanRestoreOperations &&
        ReferenceEquals( controller, _session.Controller ) &&
        ReferenceEquals( _debugCopy, source ) &&
        !source.IsCancellationRequested;

    internal void Cancel( )
    {
        _debugCopy?.Cancel( );
        _debugCopy = null;
    }
}

file static class DiagnosticTiming
{
    internal const int ClipboardTimeoutSeconds = 5;
}
