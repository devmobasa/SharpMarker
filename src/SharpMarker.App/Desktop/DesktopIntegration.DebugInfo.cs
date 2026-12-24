using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging;
using SharpMarker.Foundation;
using SharpMarker.Services;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Processes;

namespace SharpMarker.App;

internal sealed partial class DesktopIntegration
{
    internal Func<CancellationToken, Task<CaptureReportDetails>> PrepareProblemReport( )
    {
        var refusals = _receipts.Snapshot( );
        var words = _controller.UiText.Capture;
        var doctor = _host.LanguageText.Report;

        return stop => CollectProblemReportAsync( refusals, doctor, words.ProblemReportDiagnosticMissing, stop );
    }

    private async Task<CaptureReportDetails> CollectProblemReportAsync( ImmutableArray<ReceivedCommand> entries, DoctorText text, string missing,
        CancellationToken stop )
    {
        var refusals = entries
            .Where( entry => entry.Refusal is not null )
            .Select( FormatRefusal )
            .ToArray( );

        var debug = await ProblemDebugInfoAsync( text, missing, stop )
            .ConfigureAwait( false );
        return new( debug, refusals.Length == 0 ? missing : string.Join( Environment.NewLine, refusals ) );
    }

    private static string FormatRefusal( ReceivedCommand entry ) =>
        string.Create( CultureInfo.InvariantCulture, $"{entry.Time:O}\t{entry.Source}\t{entry.Command}\t{entry.Refusal}" );

    private async Task<string> ProblemDebugInfoAsync( DoctorText text, string missing, CancellationToken stop )
    {
        try
        {
            var report = await _debugInfo( stop )
                .ConfigureAwait( false );

            return DoctorTextReport.Format( report, text );
        }
        catch ( Exception error ) when ( error is not OperationCanceledException && !FailureCause.IsOutOfMemory( error ) )
        {
            _logger.LogWarning( error, "Could not collect the problem report's debug information." );

            return missing;
        }
    }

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

        var build = _debugInfo;
        var clipboard = _host.Clipboard;
        var words = _host.LanguageText.Report;
        Jobs.Start( OwnerJob.DebugInfo, async stop =>
        {
            var copied = await CopyReportAsync( build, clipboard, words, stop )
                .ConfigureAwait( false );

            if ( copied is null || stop.IsCancellationRequested )
            {
                return;
            }

            _post( copied );
        } );
    }

    private async Task<DebugInfoCopied?> CopyReportAsync( Func<CancellationToken, Task<DoctorReport>> build, ClipboardService clipboard,
        DoctorText words, CancellationToken stop )
    {
        try
        {
            var report = await build( stop )
                .ConfigureAwait( false );

            var text = Encoding.UTF8.GetBytes( DoctorTextReport.Format( report, words ) );
            var written = await clipboard
                .WriteAsync( text, LocalNames.Text, stop )
                .ConfigureAwait( false );

            if ( stop.IsCancellationRequested )
            {
                return null;
            }

            if ( !written.Success )
            {
                _logger.LogWarning( "Copy debug info failed: exit {ExitCode}, failure {Failure}, stderr {Error}.", written.ExitCode, written.Failure,
                    written.Error );
            }

            return new( written.Success, written.Feedback );
        }
        catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
        {
            throw;
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            _logger.LogWarning( error, "Copy debug info could not build the report." );

            return new( false );
        }
    }

    private void ShowDebugInfoResult( DebugInfoCopied result )
    {
        _copyingDebugInfo = false;
        Notifications.Completed( new( result.Feedback ) );
        var notices = _controller.UiText.AppNotices;
        ReportDebugInfo( result.Copied ? notices.DebugInfoCopied : notices.DebugInfoNotCopied );
    }

    /// <summary>A shown overlay says it in a notice; while hidden, as after the tray item, a desktop notification titled with the item says it.</summary>
    private void ReportDebugInfo( string message )
    {
        if ( _host.Overlay is not { } overlay )
        {
            Notifications.Send( _host.LanguageText.Tray.TrayCopyDebugInfo, message );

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
