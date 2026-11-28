using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public abstract partial class WorkerNoticesText
{
    public abstract string CaptureSaved( string? file );

    public abstract string ReplayCopied( string file );

    public abstract string ReplayCopyLeftAlone( string file );

    public abstract string ReplayCopyFailed( string file );

    public abstract string CopiedRegion( int width, int height );

    public abstract string ScreenshotSaveFailed( string error );

    public abstract string PdfSaveFailed( string error );

    public abstract string ScreenshotDurabilityUnconfirmed( string error );

    public abstract string PdfDurabilityUnconfirmed( string error );

    public abstract string SavedAndCopied( string saved );

    public abstract string SavedAndCopyFailed( string saved );

    public abstract string FreezeVerificationFailed( string reason );

    public abstract string PdfRenderFailed( string error );

    public abstract string SvgRenderFailed( string error );

    public abstract string ReplayEncodeFailed( string error );

    public abstract string RecordingFailed( string error );

    public abstract string SvgFilesSaved( int count );

    public abstract string SceneExportFailed( string name, string reason );

    public abstract string BufferResolutionFallback( string message );

    public abstract string CaptureNeedsDirect( string message );
}

public sealed partial class EnglishWorkerNoticesText
{
    private readonly string _replayCopied;

    private readonly string _replayCopyLeftAlone;

    private readonly string _replayCopyFailed;

    public override string ReplayCopied( string file ) => string.Format( CultureInfo.InvariantCulture, _replayCopied, file );

    public override string ReplayCopyLeftAlone( string file ) => string.Format( CultureInfo.InvariantCulture, _replayCopyLeftAlone, file );

    public override string ReplayCopyFailed( string file ) => string.Format( CultureInfo.InvariantCulture, _replayCopyFailed, file );

    private readonly string _captureSaved;

    private readonly string _copiedRegion;

    private readonly string _screenshotSaveFailed;

    private readonly string _pdfSaveFailed;

    private readonly string _screenshotDurabilityUnconfirmed;

    private readonly string _pdfDurabilityUnconfirmed;

    private readonly string _savedAndCopied;

    private readonly string _savedAndCopyFailed;

    private readonly string _freezeVerificationFailed;

    private readonly string _pdfRenderFailed;

    private readonly string _svgRenderFailed;

    private readonly string _recordingFailed;

    private readonly string _replayEncodeFailed;

    private readonly string _svgFilesSaved;

    private readonly string _sceneExportFailed;

    private readonly string _bufferResolutionFallback;

    private readonly string _captureNeedsDirect;

    public override string CaptureSaved( string? file ) => string.Format( CultureInfo.InvariantCulture, _captureSaved, file );

    public override string CopiedRegion( int width, int height ) => string.Format( CultureInfo.InvariantCulture, _copiedRegion, width, height );

    public override string ScreenshotSaveFailed( string error ) => string.Format( CultureInfo.InvariantCulture, _screenshotSaveFailed, error );

    public override string PdfSaveFailed( string error ) => string.Format( CultureInfo.InvariantCulture, _pdfSaveFailed, error );

    public override string ScreenshotDurabilityUnconfirmed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, _screenshotDurabilityUnconfirmed, error );

    public override string PdfDurabilityUnconfirmed( string error ) => string.Format( CultureInfo.InvariantCulture, _pdfDurabilityUnconfirmed, error );

    public override string SavedAndCopied( string saved ) => string.Format( CultureInfo.InvariantCulture, _savedAndCopied, saved );

    public override string SavedAndCopyFailed( string saved ) => string.Format( CultureInfo.InvariantCulture, _savedAndCopyFailed, saved );

    public override string FreezeVerificationFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, _freezeVerificationFailed, reason );

    public override string PdfRenderFailed( string error ) => string.Format( CultureInfo.InvariantCulture, _pdfRenderFailed, error );

    public override string SvgRenderFailed( string error ) => string.Format( CultureInfo.InvariantCulture, _svgRenderFailed, error );

    public override string RecordingFailed( string error ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _recordingFailed, error );

    public override string ReplayEncodeFailed( string error ) => string.Format( CultureInfo.InvariantCulture, _replayEncodeFailed, error );

    public override string SvgFilesSaved( int count ) => string.Format( CultureInfo.InvariantCulture, _svgFilesSaved, count );

    public override string SceneExportFailed( string name, string reason ) => string.Format( CultureInfo.InvariantCulture, _sceneExportFailed, name, reason );

    public override string BufferResolutionFallback( string message ) => string.Format( CultureInfo.InvariantCulture, _bufferResolutionFallback, message );

    public override string CaptureNeedsDirect( string message ) => string.Format( CultureInfo.InvariantCulture, _captureNeedsDirect, message );
}
