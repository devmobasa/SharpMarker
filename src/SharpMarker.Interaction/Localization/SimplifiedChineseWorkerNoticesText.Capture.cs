using System.Globalization;

namespace SharpMarker.Interaction.Localization;

public sealed partial class SimplifiedChineseWorkerNoticesText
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
