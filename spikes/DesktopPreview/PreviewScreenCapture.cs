using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Platform.Mac;
using SharpMarker.Services.Capture;
using SkiaSharp;
using ConfigTokens = SharpMarker.Config.TokenNames;
using ImageFormats = SharpMarker.Services.TokenNames;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewScreenCapture( MacScreenCapture capture, IPreviewImageClipboard clipboard, IMacCaptureCatalog? catalog = null )
{
    private readonly PreviewExportService _delivery = new( clipboard );

    internal bool HasAccess => capture.HasAccess( );

    internal MacDesktopSnapshot? ReadDesktop( ) => catalog?.Read( );

    internal static string RetryCommand( CaptureScreen request ) => request.Area switch
    {
        CaptureNames.WindowArea => CommandNames.CaptureActiveWindow,
        CaptureNames.MonitorsArea => CommandNames.CaptureAllMonitors,
        _ => RetrySinkCommand( request.Sink )
    };

    private static string RetrySinkCommand( string sink ) => sink switch
    {
        ConfigTokens.Clipboard => CommandNames.CaptureClipboardFull,
        PreviewExportNames.FileSink => CommandNames.CaptureFileFull,
        _ => CommandNames.CaptureFullScreen
    };

    internal async Task<OperationCompletion<OperationMessage>> RunAsync( PreviewCaptureTarget target, string sink, CaptureConfig config, CaptureName name,
        CancellationToken stop )
    {
        var result = await capture
            .CaptureAuthorizedAsync( target.ToMac( ), stop )
            .ConfigureAwait( false );
        if ( result.Frame is not { } frame )
        {
            return new OperationFailure( result.Failure.Notice( ) );
        }

        return await Task.Run( async ( ) =>
        {
            stop.ThrowIfCancellationRequested( );
            var raster = new RasterPixels( frame.Width, frame.Height, frame.Bgra.AsMemory( ) );
            var bytes = CapturePixels.Encode( raster, config.Format );
            var png = ClipboardPng( bytes, config.Format );
            if ( bytes is null || png is null )
            {
                return OperationCompletion<OperationMessage>.Failed( WorkerNoticeId.ScreenshotIncomplete );
            }

            return await _delivery
                .DeliverCaptureAsync( bytes, png, sink, config, name, stop )
                .ConfigureAwait( false );
        }, stop )
            .ConfigureAwait( false );
    }

    internal bool AuthorizeBackgroundCapture( )
    {
        Dispatcher.UIThread.VerifyAccess( );

        return capture.RequestAccessExplicit( );
    }

    internal async Task<PreviewCaptureResult> CaptureBackgroundAsync( PreviewCaptureTarget target, CancellationToken stop )
    {
        var result = await capture
            .CaptureAuthorizedAsync( target.ToMac( ), stop )
            .ConfigureAwait( false );

        return result.ToPreview( );
    }

    internal Task<OperationCompletion<OperationMessage>> DeliverAsync( byte[] bytes, string sink, CaptureConfig config, CaptureName name,
        CancellationToken stop )
    {
        var png = ClipboardPng( bytes, config.Format );
        if ( png is null )
        {
            return Task.FromResult( OperationCompletion<OperationMessage>.Failed( WorkerNoticeId.ScreenshotIncomplete ) );
        }

        return _delivery.DeliverCaptureAsync( bytes, png, sink, config, name, stop );
    }

    private static byte[]? ClipboardPng( byte[]? bytes, string format )
    {
        if ( bytes is null || format == ImageFormats.Png )
        {
            return bytes;
        }

        // The native transport uses PNG/TIFF; keep the pixels of the configured JPEG, as Linux clipboard delivery does.
        using var bitmap = SKBitmap.Decode( bytes );
        if ( bitmap is null )
        {
            return null;
        }

        using var encoded = bitmap.Encode( SKEncodedImageFormat.Png, EncodingNames.PngQuality );

        return encoded?.ToArray( );
    }

    private static class EncodingNames
    {
        internal const int PngQuality = 100;
    }
}
