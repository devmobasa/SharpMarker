using SharpMarker.Config;
using SharpMarker.Interaction;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// Where a session and its helpers report a failure whose cause the user is not shown. The name and the error's type go to the host's log, or
/// to standard error when the host has none, and the last few stay for the debug information. Workers may report from any thread.
/// </summary>
internal sealed class PreviewFailures( TextWriter? console = null )
{
    private readonly Lock _gate = new( );

    private readonly Queue<string> _recent = new( );

    private PreviewDiagnosticLog? _log;

    /// <summary>A log that records each failure as an error in the app's run log; null without a run log.</summary>
    internal static PreviewDiagnosticLog? LogTo( WindowsRunLog? log )
    {
        if ( log is null )
        {
            return null;
        }

        return ( name, error ) => log.Record( LogLevel.Error, name, TypeName( error ) );
    }

    internal void SendTo( PreviewDiagnosticLog? log ) => Volatile.Write( ref _log, log );

    /// <summary>Records the failure by name. The error's message is left out, because it can hold a path or text from a drawing.</summary>
    internal void Report( string name, Exception? error = null )
    {
        var line = error is null ? name : $"{name}: {TypeName( error )}";
        Keep( line );
        if ( Volatile.Read( ref _log ) is { } log )
        {
            log( name, error );
        }
        else
        {
            (console ?? Console.Error).WriteLine( line );
        }
    }

    /// <summary>The last failures, oldest first, for the debug information.</summary>
    internal string DescribeRecent( )
    {
        lock ( _gate )
        {
            return _recent.Count == 0 ? "none" : string.Join( ", ", _recent );
        }
    }

    private void Keep( string line )
    {
        lock ( _gate )
        {
            _recent.Enqueue( line );
            if ( _recent.Count > KeptFailures )
            {
                _recent.Dequeue( );
            }
        }
    }

    private static string TypeName( Exception? error ) => error?.GetType( ).Name ?? "";

    private const int KeptFailures = 5;
}

/// <summary>The names under which the desktop hosts report failures.</summary>
internal static class PreviewFailureNames
{
    internal const string RecoveryClose = "preview.recovery-close";

    internal const string RecoverySave = "preview.recovery-save";

    internal const string RecoveryStart = "preview.recovery-start";

    internal const string RecoveryArchive = "preview.recovery-archive";

    internal const string RecoveryCleanup = "preview.recovery-cleanup";

    internal const string SavedDrawingRead = "preview.saved-drawing-read";

    internal const string FileAction = "preview.file-action";

    internal const string Settings = "preview.settings";

    internal const string SettingsShutdown = "preview.settings-shutdown";

    internal const string DamagedSettingsCopy = "preview.damaged-settings-copy";

    internal const string ClipboardImage = "preview.clipboard-image";

    internal const string ProblemReport = "preview.problem-report";

    internal const string DebugInfo = "preview.debug-info";

    internal const string ExportNameTaken = "preview.export-name-taken";

    internal const string ExportPagesKept = "preview.export-pages-kept";

    internal const string CaptureWindow = "preview.capture-window";

    internal const string CaptureTarget = "preview.capture-target";

    internal const string CaptureExclusion = "preview.capture-exclusion";

    internal const string CapturePermission = "preview.capture-permission";

    internal const string WindowList = "preview.window-list";

    internal const string RecordingSave = "preview.recording-save";

    internal const string RecordingAbandon = "preview.recording-abandon";

    internal const string RecordingShutdown = "preview.recording-shutdown";

    internal const string SavedFolder = "preview.saved-folder";

    internal const string StaleSavedFolder = "preview.saved-folder-stale";

    internal const string FrameBatch = "preview.frame-batch";

    internal const string UpdateCheck = "preview.update-check";

    internal const string Release = "preview.release";

    /// <summary>The name of a failed worker, which is the kind of operation it ran, such as "preview.SaveSvg".</summary>
    internal static string Operation( OperationRequest request ) => $"preview.{request.GetType( ).Name}";
}
