using Microsoft.Extensions.Logging;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Operations;
using Wayscriber.Services.Clipboard;
using ConfigTokens = global::Wayscriber.Config;
using InteractionTokens = global::Wayscriber.Interaction.Names;

namespace Wayscriber.Services.Capture;

/// <summary>The delivery's outcome; <paramref name="SavedPath"/> names the file when one was saved.</summary>
public sealed record CaptureDeliveryResult( bool Success, bool Exit, WorkerNotice Feedback, string? SavedPath = null );

/// <summary>Capture and deliver on a worker; keep successful sinks when another sink fails.</summary>
public sealed class CaptureDeliveryService(
    ILogger logger,
    ClipboardService clipboard,
    CaptureService? capture = null,
    PortalCaptureService? portal = null,
    CaptureFileSaver? files = null,
    bool? exitAfterCapture = null, CaptureRecents? recents = null, TimeProvider? time = null )
{
    private readonly CaptureService _capture = capture ?? new( time ?? TimeProvider.System );

    private readonly PortalCaptureService _portal = portal ?? new( logger );

    private readonly CaptureFileSaver _files = files ?? new( );

    /// <param name="others">The other outputs, for a region or window that reaches into them.</param>
    public async Task<CaptureDeliveryResult> RunAsync( CaptureGeometry output, string area, string sink, CaptureConfig config, CaptureName name,
        CancellationToken stop, AcquisitionLifecycle? lifecycle = null, IReadOnlyList<CaptureGeometry>? others = null, bool drawings = false )
    {
        var result = await _capture
            .CaptureAsync( output, area, stop, others )
            .ConfigureAwait( false );

        stop.ThrowIfCancellationRequested( );
        if ( result is { Success: false, Canceled: false } && config.AllowPortalFallback )
        {
            if ( lifecycle is not null )
            {
                await lifecycle
                    .InteractiveRequested( stop )
                    .ConfigureAwait( false );
            }

            result = await _portal
                .CaptureAsync( area, stop )
                .ConfigureAwait( false );
        }

        if ( !result.Success )
        {
            return new( false, false, result.Failure ?? new FixedWorkerNotice( WorkerNoticeId.ScreenshotUnavailable ) );
        }

        if ( lifecycle is not null )
        {
            await lifecycle
                .PixelsAcquired( stop )
                .ConfigureAwait( false );
        }

        // Direct pixels are encoded only now, with the overlay back: compressing a 4K PNG takes most of a second. The portal gives a PNG.
        var bytes = result.Pixels is { } raster ? CapturePixels.Encode( raster, config.Format ) : CapturePixels.Encode( result.Png!, config.Format );
        if ( bytes is null )
        {
            return new( false, false, WorkerNoticeId.ScreenshotIncomplete );
        }

        return await DeliverAsync( bytes, sink, config, name, stop, drawings, result.App, result.Window )
            .ConfigureAwait( false );
    }

    public Task<CaptureDeliveryResult> DeliverAsync( byte[] bytes, string sink, CaptureConfig config, CaptureName name, CancellationToken stop,
        bool drawings = false, string? app = null, string? window = null ) =>
        DeliverAsync( bytes, sink, config, name, stop, drawings, app, window, collectTemporaries: true );

    /// <param name="collectTemporaries">Collect on the first file of a batch sharing one destination.</param>
    public async Task<CaptureDeliveryResult> DeliverAsync( byte[] bytes, string sink, CaptureConfig config, CaptureName name, CancellationToken stop,
        bool drawings, string? app, string? window, bool collectTemporaries )
    {
        WorkerNotice? fileNotice = null;
        var clipboardRequested = false;
        var clipboardCopied = false;
        WorkerNotice? clipboardFailure = null;
        var success = true;
        string? savedPath = null;
        if ( sink != ConfigTokens.TokenNames.Clipboard )
        {
            stop.ThrowIfCancellationRequested( );
            var now = (time ?? TimeProvider.System).GetLocalNow( );
            var saved = _files.Save( config.ScreenshotDirectory, config.FilenameTemplate, name, config.Format, bytes, now,
                stop, directoryResolved: false, collectTemporaries );

            // The notice names the file; the full path travels separately for Copy path and Open folder.
            var file = saved switch
            {
                CaptureFileResult.Published confirmed => (Success: true, Path: ( string? ) confirmed.Path,
                    Notice: ( WorkerNotice ) new CaptureSavedNotice( Path.GetFileName( confirmed.Path ) )),
                CaptureFileResult.PublishedUnconfirmed warning => (Success: false, Path: ( string? ) null, Notice: warning.Warning),
                CaptureFileResult.NotPublished failed => (Success: false, Path: ( string? ) null, Notice: failed.Failure),
                null => throw new InvalidOperationException( )
            };

            if ( file.Path is { } path )
            {
                recents?.Record( new( now.ToUniversalTime( ), path, drawings, app, window ) );
            }

            success &= file.Success;
            savedPath = file.Path;
            fileNotice = file.Notice;
        }

        if ( sink is ConfigTokens.TokenNames.Clipboard or ConfigTokens.TokenNames.Both ||
             sink == InteractionTokens.TokenNames.Default && config.CopyToClipboard )
        {
            var copied = await clipboard
                .WriteAsync( bytes, config.Format, stop )
                .ConfigureAwait( false );

            success &= copied.Success;
            clipboardRequested = true;
            clipboardCopied = copied.Success;
            clipboardFailure = copied.Feedback;
        }

        return new( success, success && (exitAfterCapture ?? (sink == ConfigTokens.TokenNames.Clipboard || config.ExitAfterCapture)),
            new CaptureDeliveredNotice( fileNotice, clipboardRequested, clipboardCopied ) { ClipboardFailure = clipboardFailure }, savedPath );
    }
}
