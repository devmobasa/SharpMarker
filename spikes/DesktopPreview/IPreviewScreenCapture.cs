using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Capture;
using ConfigTokens = SharpMarker.Config.TokenNames;
using ImageFormats = SharpMarker.Services.TokenNames;

namespace SharpMarker.DesktopPreview;

/// <summary>
/// The screen capture the session drives: area screenshots, background freezes, the eyedropper, the window picker and annotated exports
/// of the live desktop. The Mac preview composes ScreenCaptureKit's; a build without one passes none, and those paths answer that
/// capture is unavailable.
/// </summary>
internal interface IPreviewScreenCapture
{
    bool HasAccess { get; }

    /// <summary>The system settings page where the person grants capture access; the session opens it after a denial.</summary>
    string AccessSettingsTarget { get; }

    /// <summary>Asks for capture access from the UI thread; true when it is granted.</summary>
    bool AuthorizeBackgroundCapture( );

    /// <summary>Remembers the external window in front before Draw activates the overlay. No permission prompt or pixel acquisition.</summary>
    void RememberActiveWindow( );

    /// <summary>The displays and windows now; null when this capture cannot list them.</summary>
    PreviewDesktopSnapshot? ReadDesktop( );

    /// <summary>One capture batch on the target's display as the desktop lays it out; null when that display no longer matches the target.</summary>
    IPreviewDesktopCapture? CreateDesktop( PreviewCaptureTarget target, Size2 viewport, PreviewDesktopSnapshot? desktop );

    Task<OperationCompletion<OperationMessage>> RunAreaAsync( PreviewCaptureTarget target, CaptureScreen request, PreviewCaptureJob job,
        PreviewCaptureAssets assets, CancellationToken stop );

    Task<PreviewCaptureResult> CaptureBackgroundAsync( PreviewCaptureTarget target, CancellationToken stop );

    Task<OperationCompletion<Rgba>> SampleAsync( PreviewCaptureTarget target, PreviewSampleLocation location, TimeProvider time,
        CancellationToken stop );

    /// <summary>Delivers an encoded screenshot to its file, the clipboard or both, through this capture's own clipboard.</summary>
    Task<OperationCompletion<OperationMessage>> DeliverAsync( byte[] bytes, string sink, CaptureConfig config, CaptureName name, CancellationToken stop,
        bool drawings = false );
}

/// <summary>One capture batch on one display layout, with the geometry of the display it was made for.</summary>
internal interface IPreviewDesktopCapture : IDesktopCapture
{
    CaptureGeometry Geometry { get; }
}

/// <summary>Where the session sends the person to grant capture access.</summary>
internal static class PreviewCaptureAccess
{
    /// <summary>The screen capture's own settings page. A build without screen capture has none to open.</summary>
    internal static string SettingsTarget( IPreviewScreenCapture? capture )
    {
        if ( capture is null )
        {
            throw new InvalidOperationException( "This build has no screen capture whose access settings could be opened." );
        }

        return capture.AccessSettingsTarget;
    }
}

/// <summary>What an area screenshot captures from: the session's drawing, view and capture settings when it was asked for.</summary>
internal sealed record PreviewCaptureJob( Session Snapshot, Viewport Viewport, CaptureConfig Config, CaptureName Name, bool Antialiasing, InkColors Colors )
{
    internal CaptureReportDetails? Report { get; init; }

    internal CaptureText? Text { get; init; }

    internal static PreviewCaptureJob For( PreviewSession session, CaptureScreen request )
    {
        var controller = session.Controller;
        var snapshot = controller.State.Session;
        var name = PreviewExportService.Name( snapshot, snapshot.Document.ActiveScene );
        var job = new PreviewCaptureJob( snapshot, controller.State.Viewport, controller.State.Config.Capture, name, controller.Antialiasing,
            controller.ExportColors );

        return request.ProblemReport ? job with { Text = controller.UiText.Capture, Report = DescribeProblem( session ) } : job;
    }

    private static CaptureReportDetails DescribeProblem( PreviewSession session )
    {
        var missing = session.Controller.UiText.Capture.ProblemReportDiagnosticMissing;
        var history = session.Controller.State.Operations.History;
        var failures = Enumerable
            .Range( 0, history.Count )
            .Select( index => history[index] )
            .Where( entry => entry.State == ActivityState.Failed && entry.Reason is not null )
            .Select( entry => $"{entry.Name}: {entry.Reason}" )
            .ToArray( );

        var debug = ReportDebugInfo( session, missing );

        return new( debug, failures.Length == 0 ? missing : string.Join( Environment.NewLine, failures ) );
    }

    private static string ReportDebugInfo( PreviewSession session, string missing )
    {
        try
        {
            return session.DescribeDebugInfo( );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException and not OperationCanceledException )
        {
            session.Links.Failures.Report( PreviewFailureNames.DebugInfo, error );

            return missing;
        }
    }
}

/// <summary>The command that retries a screenshot: the same area, or a full screenshot to the same place.</summary>
internal static class PreviewCaptureRetry
{
    internal static bool CanAuthorizeScreenshot( CaptureScreen request, IPreviewScreenCapture? capture, PreviewCaptureTarget? target, string format ) =>
        request.Area != CaptureNames.RegionArea && capture is not null && target is not null &&
        (request.ProblemReport || format is ImageFormats.Png or ImageFormats.Jpg or ImageFormats.Jpeg);

    internal static bool RequiresAuthorization( string command ) => IsRegionCommand( command ) ||
        command is CommandNames.ToggleFreeze or CommandNames.ZoomIn or CommandNames.PickScreenColor;

    internal static bool IsRegionCommand( string command ) => command is CommandNames.CaptureClipboardRegion or CommandNames.CaptureFileRegion or
        CommandNames.CaptureClipboardSelection or CommandNames.CaptureFileSelection or CommandNames.CaptureSelection or
        CommandNames.CaptureRegionInteractive or CommandNames.CaptureRegionObject or CommandNames.CopyTextFromScreen;

    internal static string Command( CaptureScreen request ) => request.ProblemReport ? CommandNames.ReportProblem : AreaCommand( request );

    private static string AreaCommand( CaptureScreen request ) => request.Area switch
    {
        CaptureNames.WindowArea => CommandNames.CaptureActiveWindow,
        CaptureNames.MonitorsArea => CommandNames.CaptureAllMonitors,
        _ => SinkCommand( request.Sink )
    };

    private static string SinkCommand( string sink ) => sink switch
    {
        ConfigTokens.Clipboard => CommandNames.CaptureClipboardFull,
        PreviewExportNames.FileSink => CommandNames.CaptureFileFull,
        _ => CommandNames.CaptureFullScreen
    };
}
