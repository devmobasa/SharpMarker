using Avalonia;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewSession
{
    internal Func<string>? DiagnosticsRequested { get; set; }

    internal Func<string, CancellationToken, Task>? DebugTextRequested { get; set; }

    internal event Action<string>? HostNoticeChanged;

    internal Task DebugInfoWork { get; private set; } = Task.CompletedTask;

    private CancellationTokenSource? _debugCopy;

    private void StartCopyDebugInfo( )
    {
        if ( !CanRestoreOperations )
        {
            return;
        }

        if ( _debugCopy is not null )
        {
            TellHostNotice( Controller.UiText.AppNotices.DebugInfoAlreadyCollecting );

            return;
        }

        var controller = Controller;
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
            TellHostNotice( notices.DebugInfoCollecting );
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
                TellHostNotice( notices.DebugInfoCopied );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            if ( IsDebugCopyCurrent( controller, source ) )
            {
                Links.Failures.Report( PreviewFailureNames.DebugInfo, error );
                TellHostNotice( error is PreviewClipboardException clipboard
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
            ScreenCapture is not null || HasDisplayCapture ? "Desktop acquisition: available" : "Desktop acquisition: unavailable",
            DescribeCapturePermission( ),
            DescribeScreenRecording( ),
            $"Recent failures: {Links.Failures.DescribeRecent( )}",
            $"Update checks: {Links.DescribeUpdateChecks( )}"
        ];

        return string.Join( Environment.NewLine, lines );
    }

    private string DescribeCapturePermission( )
    {
        if ( ScreenCapture is null )
        {
            return "Screen Recording permission: unknown";
        }

        return ScreenCapture.HasAccess ? "Screen Recording permission: granted" : "Screen Recording permission: not granted";
    }

    private string DescribeScreenRecording( ) => Controller.State.Recording switch
    {
        RecordingPhase.Ready => "Screen recording: ready",
        RecordingPhase.Starting => "Screen recording: starting",
        RecordingPhase.Recording => "Screen recording: active",
        RecordingPhase.Finishing => "Screen recording: finishing",
        _ => "Screen recording: idle"
    };

    private bool IsDebugCopyCurrent( InteractionController controller, CancellationTokenSource source ) =>
        CanRestoreOperations && ReferenceEquals( controller, Controller ) && ReferenceEquals( _debugCopy, source ) && !source.IsCancellationRequested;

    private void CancelDebugInfo( )
    {
        _debugCopy?.Cancel( );
        _debugCopy = null;
    }

    internal void TellHostNotice( string text )
    {
        Notice = text;
        Controller.Tell( text );
        HostNoticeChanged?.Invoke( text );
        NotifyOperationChanged( );
    }
}

file static class DiagnosticTiming
{
    internal const int ClipboardTimeoutSeconds = 5;
}
