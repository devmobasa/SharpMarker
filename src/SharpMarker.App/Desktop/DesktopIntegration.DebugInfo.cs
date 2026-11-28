using System.Text;
using Microsoft.Extensions.Logging;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

internal sealed partial class DesktopIntegration
{
    private bool _copyingDebugInfo;

    /// <summary>
    /// Copy debug info builds the same report as <c>wayscriber --doctor</c> off the owner thread and copies its text in the interface
    /// language selected when it started. It holds neither the document nor the overlay, so drawing goes on while it collects.
    /// </summary>
    private void StartCopyDebugInfo( )
    {
        if ( _copyingDebugInfo )
        {
            ReportDebugInfo( _controller.UiText.AppNotices.DebugInfoAlreadyCollecting );

            return;
        }

        _copyingDebugInfo = true;
        if ( _host.Overlay is { } overlay )
        {
            _controller.Tell( _controller.UiText.AppNotices.DebugInfoCollecting );
            overlay.RequestFrame( );
        }

        _ = PostDebugInfoAsync( _debugInfo, _host.Clipboard, _host.LanguageText.Report );
    }

    private async Task PostDebugInfoAsync( Func<CancellationToken, Task<DoctorReport>> build, ClipboardService clipboard, DoctorText words )
    {
        var copied = await Task
            .Run( ( ) => CopyReportAsync( build, clipboard, words ) )
            .ConfigureAwait( false );

        _completions.Post( copied );
    }

    private async Task<DebugInfoCopied> CopyReportAsync( Func<CancellationToken, Task<DoctorReport>> build, ClipboardService clipboard, DoctorText words )
    {
        try
        {
            var report = await build( CancellationToken.None )
                .ConfigureAwait( false );

            var text = Encoding.UTF8.GetBytes( DoctorTextReport.Format( report, words ) );
            var written = await clipboard
                .WriteAsync( text, LocalNames.Text, CancellationToken.None )
                .ConfigureAwait( false );

            if ( !written.Success )
            {
                _logger.LogWarning( "Copy debug info failed: exit {ExitCode}, failure {Failure}, stderr {Error}.", written.ExitCode, written.Failure,
                    written.Error );
            }

            return new( written.Success, written.Feedback );
        }
        catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
        {
            _logger.LogWarning( error, "Copy debug info could not build the report." );

            return new( false );
        }
    }

    private void ShowDebugInfoResult( DebugInfoCopied result )
    {
        _copyingDebugInfo = false;
        Notifications.Completed( result.Feedback );
        var notices = _controller.UiText.AppNotices;
        ReportDebugInfo( result.Copied ? notices.DebugInfoCopied : notices.DebugInfoNotCopied );
    }

    /// <summary>A shown overlay says it in a notice; while hidden, as after the tray item, a desktop notification titled with the item says it.</summary>
    private void ReportDebugInfo( string message )
    {
        if ( _host.Overlay is not { } overlay )
        {
            _ = Notifications.SendAsync( _host.LanguageText.Tray.TrayCopyDebugInfo, message );

            return;
        }

        _controller.Tell( message );
        overlay.RequestFrame( );
    }
}

file static class LocalNames
{
    internal const string Text = "text";
}
