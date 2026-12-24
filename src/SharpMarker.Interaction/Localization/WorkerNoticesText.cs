using System.Globalization;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Localization;

/// <summary>Completion messages for App and Services operations, resolved only when the owner accepts their results.</summary>
public sealed partial class WorkerNoticesText
{
    public required IReadOnlyDictionary<WorkerCode, string> Codes { get; init; }

    public required IReadOnlyDictionary<WorkerNoticeId, string> Messages { get; init; }

    public required string RecognitionLanguageMissingFormat { get; init; }

    public required string AboutClipboardFailedFormat { get; init; }

    public required string SessionSaveFailedFormat { get; init; }

    public required string SessionShapesOverLimitFormat { get; init; }

    public required string SessionStorageWarningFormat { get; init; }

    public required string NoOutputNamedFormat { get; init; }

    public required string CaptureBackendFailedFormat { get; init; }

    public required string CaptureBackendsFailedFormat { get; init; }

    public required string UpdateCurrentFormat { get; init; }

    public required string UpdateSourceAvailableFormat { get; init; }

    public required string UpdateFailedFormat { get; init; }

    public required string UpdateSkippedFormat { get; init; }

    public required string GitCheckFailedFormat { get; init; }

    public required string ReleaseHttpFailedFormat { get; init; }

    public required string ReleaseAvailableFormat { get; init; }

    public required string FallbackChooserFailedFormat { get; init; }

    public required string SettingsFailedFormat { get; init; }

    public required string SettingsIncompleteFormat { get; init; }

    public required string AboutFailedFormat { get; init; }

    public required string AboutIncompleteFormat { get; init; }

    public required string FolderOpenFailedFormat { get; init; }

    public required string DrawingsUnavailableFormat { get; init; }

    public required string CaptureSavedFormat { get; init; }

    public required string ReplayCopiedFormat { get; init; }

    public required string ReplayCopyLeftAloneFormat { get; init; }

    public required string ReplayCopyFailedFormat { get; init; }

    public required string CopiedRegionFormat { get; init; }

    public required string ScreenshotSaveFailedFormat { get; init; }

    public required string PdfSaveFailedFormat { get; init; }

    public required string ScreenshotDurabilityUnconfirmedFormat { get; init; }

    public required string PdfDurabilityUnconfirmedFormat { get; init; }

    public required string SavedAndCopiedFormat { get; init; }

    public required string SavedAndCopyFailedFormat { get; init; }

    public required string FreezeVerificationFailedFormat { get; init; }

    public required string PdfRenderFailedFormat { get; init; }

    public required string SvgRenderFailedFormat { get; init; }

    public required string RecordingFailedFormat { get; init; }

    public required string ReplayEncodeFailedFormat { get; init; }

    public required string SvgFilesSavedFormat { get; init; }

    public required string SceneExportFailedFormat { get; init; }

    public required string BufferResolutionFallbackFormat { get; init; }

    public required string CaptureNeedsDirectFormat { get; init; }

    public string ProcessExit( int code ) => string.Format( CultureInfo.InvariantCulture, Messages[WorkerNoticeId.ProcessExit], code );

    /// <summary>A numbered SVG export that stopped part way: why, the folder its saved pages stay in, and their file names.</summary>
    public string SvgPagesKept( string reason, string folder, string pages ) =>
        string.Format( CultureInfo.InvariantCulture, Messages[WorkerNoticeId.SvgPagesKept], reason, folder, pages );

    public string RecognitionLanguageMissing( string languages ) =>
        string.Format( CultureInfo.InvariantCulture, RecognitionLanguageMissingFormat, languages );

    public string AboutClipboardFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, AboutClipboardFailedFormat, reason );

    public string SessionSaveFailed( string? code ) => string.Format( CultureInfo.InvariantCulture, SessionSaveFailedFormat, code );

    public string SessionShapesOverLimit( int limit, int shapes ) =>
        string.Format( CultureInfo.InvariantCulture, SessionShapesOverLimitFormat, limit, shapes );

    public string SessionStorageWarning( long thresholdMiB, long sizeMiB, string directory ) =>
        string.Format( CultureInfo.InvariantCulture, SessionStorageWarningFormat, thresholdMiB, sizeMiB, directory );

    public string NoOutputNamed( string name ) => string.Format( CultureInfo.InvariantCulture, NoOutputNamedFormat, name );

    public string CaptureBackendFailed( string backend, string reason ) =>
        string.Format( CultureInfo.InvariantCulture, CaptureBackendFailedFormat, backend, reason );

    public string CaptureBackendsFailed( string reasons ) => string.Format( CultureInfo.InvariantCulture, CaptureBackendsFailedFormat, reasons );

    public string UpdateCurrent( string version ) => string.Format( CultureInfo.InvariantCulture, UpdateCurrentFormat, version );

    public string UpdateSourceAvailable( string main, string revision, string checkout ) =>
        string.Format( CultureInfo.InvariantCulture, UpdateSourceAvailableFormat, main, revision, checkout );

    public string UpdateFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, UpdateFailedFormat, reason );

    public string UpdateSkipped( string reason ) => string.Format( CultureInfo.InvariantCulture, UpdateSkippedFormat, reason );

    public string GitCheckFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, GitCheckFailedFormat, reason );

    public string ReleaseHttpFailed( int code ) => string.Format( CultureInfo.InvariantCulture, ReleaseHttpFailedFormat, code );

    public string ReleaseAvailable( string candidate, string current, string page ) =>
        string.Format( CultureInfo.InvariantCulture, ReleaseAvailableFormat, candidate, current, page );

    public string FallbackChooserFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, FallbackChooserFailedFormat, reason );

    public string SettingsFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, SettingsFailedFormat, reason );

    public string SettingsIncomplete( string reason ) => string.Format( CultureInfo.InvariantCulture, SettingsIncompleteFormat, reason );

    public string AboutFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, AboutFailedFormat, reason );

    public string AboutIncomplete( string reason ) => string.Format( CultureInfo.InvariantCulture, AboutIncompleteFormat, reason );

    public string FolderOpenFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, FolderOpenFailedFormat, reason );

    public string DrawingsUnavailable( string reason ) => string.Format( CultureInfo.InvariantCulture, DrawingsUnavailableFormat, reason );

    public string CaptureSaved( string? file ) => string.Format( CultureInfo.InvariantCulture, CaptureSavedFormat, file );

    public string ReplayCopied( string file ) => string.Format( CultureInfo.InvariantCulture, ReplayCopiedFormat, file );

    public string ReplayCopyLeftAlone( string file ) => string.Format( CultureInfo.InvariantCulture, ReplayCopyLeftAloneFormat, file );

    public string ReplayCopyFailed( string file ) => string.Format( CultureInfo.InvariantCulture, ReplayCopyFailedFormat, file );

    public string CopiedRegion( int width, int height ) => string.Format( CultureInfo.InvariantCulture, CopiedRegionFormat, width, height );

    public string ScreenshotSaveFailed( string error ) => string.Format( CultureInfo.InvariantCulture, ScreenshotSaveFailedFormat, error );

    public string PdfSaveFailed( string error ) => string.Format( CultureInfo.InvariantCulture, PdfSaveFailedFormat, error );

    public string ScreenshotDurabilityUnconfirmed( string error ) =>
        string.Format( CultureInfo.InvariantCulture, ScreenshotDurabilityUnconfirmedFormat, error );

    public string PdfDurabilityUnconfirmed( string error ) => string.Format( CultureInfo.InvariantCulture, PdfDurabilityUnconfirmedFormat, error );

    public string SavedAndCopied( string saved ) => string.Format( CultureInfo.InvariantCulture, SavedAndCopiedFormat, saved );

    public string SavedAndCopyFailed( string saved ) => string.Format( CultureInfo.InvariantCulture, SavedAndCopyFailedFormat, saved );

    public string FreezeVerificationFailed( string reason ) => string.Format( CultureInfo.InvariantCulture, FreezeVerificationFailedFormat, reason );

    public string PdfRenderFailed( string error ) => string.Format( CultureInfo.InvariantCulture, PdfRenderFailedFormat, error );

    public string SvgRenderFailed( string error ) => string.Format( CultureInfo.InvariantCulture, SvgRenderFailedFormat, error );

    public string RecordingFailed( string error ) => string.Format( CultureInfo.InvariantCulture, RecordingFailedFormat, error );

    public string ReplayEncodeFailed( string error ) => string.Format( CultureInfo.InvariantCulture, ReplayEncodeFailedFormat, error );

    public string SvgFilesSaved( int count ) => string.Format( CultureInfo.InvariantCulture, SvgFilesSavedFormat, count );

    public string SceneExportFailed( string name, string reason ) => string.Format( CultureInfo.InvariantCulture, SceneExportFailedFormat, name, reason );

    public string BufferResolutionFallback( string message ) => string.Format( CultureInfo.InvariantCulture, BufferResolutionFallbackFormat, message );

    public string CaptureNeedsDirect( string message ) => string.Format( CultureInfo.InvariantCulture, CaptureNeedsDirectFormat, message );
}
