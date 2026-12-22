using System.Globalization;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Localization;

/// <summary>Completion messages for App and Services operations, resolved only when the owner accepts their results.</summary>
public abstract partial class WorkerNoticesText
{
    /// <param name="transform">The language's construction-time transform, applied once to each caption and message.</param>
    /// <param name="codes">The language's caption for each <see cref="WorkerCode"/>.</param>
    /// <param name="messages">The language's text for each <see cref="WorkerNoticeId"/>.</param>
    protected WorkerNoticesText( Func<string, string>? transform, IReadOnlyDictionary<WorkerCode, string> codes,
        IReadOnlyDictionary<WorkerNoticeId, string> messages )
    {
        Codes = TextTables.Translate( codes, transform );
        Messages = TextTables.Translate( messages, transform );
    }

    public IReadOnlyDictionary<WorkerCode, string> Codes { get; }

    public string ProcessExit( int code ) => string.Format( CultureInfo.InvariantCulture, Messages[WorkerNoticeId.ProcessExit], code );

    /// <summary>A numbered SVG export that stopped part way: why, the folder its saved pages stay in, and their file names.</summary>
    public string SvgPagesKept( string reason, string folder, string pages ) =>
        string.Format( CultureInfo.InvariantCulture, Messages[WorkerNoticeId.SvgPagesKept], reason, folder, pages );

    public IReadOnlyDictionary<WorkerNoticeId, string> Messages { get; }

    public abstract string RecognitionLanguageMissing( string languages );
}

public sealed partial class EnglishWorkerNoticesText : WorkerNoticesText
{
    private readonly string _recognitionLanguageMissing;

    public EnglishWorkerNoticesText( Func<string, string>? transform = null )
        : base( transform, EnglishWorkerCodes.Captions, EnglishWorkerMessages.Captions )
    {
        transform ??= static value => value;
        _aboutClipboardFailed = transform( "About closed, but its copied text could not be kept on the clipboard: {0}" );
        _sessionSaveFailed = transform( "Session save failed: {0}" );
        _sessionShapesOverLimit = transform( "This page has {1} shapes, above the limit of {0}. All drawings and history were kept. " +
                                            "Remove shapes or raise the limit to add more." );
        _sessionStorageWarning = transform( "Session assets reached the {0} MiB warning threshold ({1} MiB in {2}). Review saved sessions." );
        _noOutputNamed = transform( "No output is named {0}" );
        _captureBackendFailed = transform( "{0}: {1}" );
        _captureBackendsFailed = transform( "Desktop capture failed ({0})" );
        _updateCurrent = transform( "Wayscriber is up to date ({0})." );
        _updateSourceAvailable = transform( "An update is available: main is at {0}, this build is {1}. Run install-local.sh in {2}." );
        _updateFailed = transform( "Update check failed: {0}" );
        _updateSkipped = transform( "Update check skipped: {0}" );
        _gitCheckFailed = transform( "git ended with {0}." );
        _releaseHttpFailed = transform( "the feed returned HTTP {0}." );
        _releaseAvailable = transform( "Wayscriber {0} is available (this build is {1}). Release notes: {2}" );
        _fallbackChooserFailed = transform( "Fallback file chooser failed: {0}" );
        _settingsFailed = transform( "Settings failed: {0}" );
        _settingsIncomplete = transform( "Settings could not complete: {0}" );
        _aboutFailed = transform( "About window failed: {0}" );
        _aboutIncomplete = transform( "About window could not complete: {0}" );
        _folderOpenFailed = transform( "Could not open capture folder: {0}" );
        _drawingsUnavailable = transform( "Drawings unavailable: {0}. Raw capture is still available" );
        _captureSaved = transform( "Saved {0}" );
        _replayCopied = transform( "Saved {0} and copied it" );
        _replayCopyLeftAlone = transform( "Saved {0}; something else was copied meanwhile, so the clipboard was left alone" );
        _replayCopyFailed = transform( "Saved {0}, but it could not be copied" );
        _copiedRegion = transform( "Copied {0} × {1}" );
        _screenshotSaveFailed = transform( "The screenshot could not be saved: {0}" );
        _pdfSaveFailed = transform( "The PDF could not be saved: {0}" );
        _screenshotDurabilityUnconfirmed = transform( "Screenshot published, but directory durability could not be confirmed: {0}" );
        _pdfDurabilityUnconfirmed = transform( "PDF published, but directory durability could not be confirmed: {0}" );
        _savedAndCopied = transform( "{0} · Copied screenshot" );
        _savedAndCopyFailed = transform( "{0} · Clipboard copy failed; any saved file was retained" );
        _freezeVerificationFailed = transform( "Freeze screen requires a verified capture of this output. {0}" );
        _pdfRenderFailed = transform( "The PDF could not be made: {0}" );
        _svgRenderFailed = transform( "The SVG could not be made: {0}" );
        _recordingFailed = transform( "The recording could not start: {0}" );
        _replayEncodeFailed = transform( "The replay could not be saved: {0}" );
        _svgFilesSaved = transform( "Saved {0} SVG files" );
        _sceneExportFailed = transform( "{0}: {1}" );
        _bufferResolutionFallback = transform( "Native size unavailable; using buffer resolution. {0}" );
        _captureNeedsDirect = transform( "{0}. Including drawings needs direct capture; set capture.includeDrawings=false for raw portal capture" );
        _recognitionLanguageMissing = transform( "Tesseract has no language data for {0}" );
    }

    public override string RecognitionLanguageMissing( string languages ) =>
        string.Format( CultureInfo.InvariantCulture, _recognitionLanguageMissing, languages );
}

file static class EnglishWorkerCodes
{
    internal static Dictionary<WorkerCode, string> Captions { get; } = new( )
    {
        [WorkerCode.Locked] = "Locked",
        [WorkerCode.Conflict] = "Conflict",
        [WorkerCode.InvalidExisting] = "InvalidExisting",
        [WorkerCode.MissingAsset] = "MissingAsset",
        [WorkerCode.AssetLimit] = "AssetLimit",
        [WorkerCode.InvalidDocument] = "InvalidDocument",
        [WorkerCode.Io] = "Io",
        [WorkerCode.TooLarge] = "TooLarge",
        [WorkerCode.FileSizeCap] = "FileSizeCap",
        [WorkerCode.DiskFull] = "DiskFull",
        [WorkerCode.NotPermitted] = "NotPermitted",
        [WorkerCode.FolderMissing] = "FolderMissing",
        [WorkerCode.DestinationExists] = "DestinationExists",
        [WorkerCode.SourceChanged] = "SourceChanged",
        [WorkerCode.SavedNotFlushed] = "SavedNotFlushed",
        [WorkerCode.SaveFailed] = "SaveFailed",
        [WorkerCode.LoadFailed] = "LoadFailed",
        [WorkerCode.InvalidName] = "InvalidName",
        [WorkerCode.Start] = "Start",
        [WorkerCode.Timeout] = "Timeout",
        [WorkerCode.Canceled] = "Canceled",
        [WorkerCode.OutputLimit] = "OutputLimit",
        [WorkerCode.Input] = "Input",
        [WorkerCode.OutputUnknown] = "OutputUnknown",
        [WorkerCode.IncompleteGeometry] = "IncompleteGeometry",
        [WorkerCode.ViewportNotFullOutput] = "ViewportNotFullOutput",
        [WorkerCode.LayoutAmbiguous] = "LayoutAmbiguous",
        [WorkerCode.OverlappingOutputs] = "OverlappingOutputs"
    };
}

file static class EnglishWorkerMessages
{
    internal static IReadOnlyDictionary<WorkerNoticeId, string> Captions { get; } = new Dictionary<WorkerNoticeId, string>( )
    {
        [WorkerNoticeId.ClipboardHelperMissing] = "Install wl-clipboard (wl-copy and wl-paste) to copy and paste",
        [WorkerNoticeId.NotificationHelperMissing] = "Install notify-send to show desktop notifications",
        [WorkerNoticeId.FeatureUnavailable] = "This feature is not available yet",
        [WorkerNoticeId.KeyboardEmergencyKeys] = "Keyboard layout unavailable; using raw emergency keys.",
        [WorkerNoticeId.KeyboardFallback] = "Keyboard layout unavailable; using the US fallback.",
        [WorkerNoticeId.KeyboardPreviousLayout] = "Keyboard layout unavailable; keeping the previous layout.",
        [WorkerNoticeId.NoDirectCaptureReason] = "no direct capture",
        [WorkerNoticeId.ImageImportUnavailable] = "Image import is unavailable",
        [WorkerNoticeId.SessionOperationUnavailable] = "Named-session operation is unavailable",
        [WorkerNoticeId.PageImageReloadUnavailable] = "Page image reload is unavailable",
        [WorkerNoticeId.SessionDurabilityWarning] = "Session saved, but directory flush failed; durability is not confirmed.",
        [WorkerNoticeId.SessionConflictSaved] = "Saved a conflict copy; the original session was preserved.",
        [WorkerNoticeId.VisualBlur] = "Blur",
        [WorkerNoticeId.VisualPixelate] = "Pixelate",
        [WorkerNoticeId.NativeCaptureDisabled] = "Direct capture is turned off",
        [WorkerNoticeId.NativeCaptureUnavailable] = "The compositor offers no direct capture protocol",
        [WorkerNoticeId.NativeCaptureOutputChanged] = "The output changed during the capture",
        [WorkerNoticeId.NativeCaptureOverlayClosed] = "The overlay closed during the capture",
        [WorkerNoticeId.NativeCaptureTimeout] = "Desktop capture timed out",
        [WorkerNoticeId.NativeCaptureNoOutput] = "The overlay has no output to capture",
        [WorkerNoticeId.NativeShmUnsupported] = "no accepted shm format",
        [WorkerNoticeId.NativeTransformUnknown] = "an unknown transform",
        [WorkerNoticeId.NativeBufferSizeInvalid] = "an unusable buffer size",
        [WorkerNoticeId.NativeBufferStrideInvalid] = "an unusable buffer size or stride",
        [WorkerNoticeId.NativeSessionStopped] = "the session stopped",
        [WorkerNoticeId.NativeFrameFailed] = "the frame failed",
        [WorkerNoticeId.NativeAttemptTimeout] = "timed out",
        [WorkerNoticeId.CaptureSessionBusMissing] = "No D-Bus session bus is available",
        [WorkerNoticeId.UpdateSourceRevisionMissing] = "Update check unavailable: this build has no recorded source revision.",
        [WorkerNoticeId.UpdateSourceCheckoutMissing] = "Update check unavailable: the source checkout this build came from was not found.",
        [WorkerNoticeId.UpdateDisabled] = "Update check is disabled for this run.",
        [WorkerNoticeId.UpdateNoMain] = "the repository has no main branch.",
        [WorkerNoticeId.ReleaseUrlInvalid] = "the feed URL must be HTTPS without credentials, a query or a fragment.",
        [WorkerNoticeId.ReleaseDocumentEmpty] = "the release document is empty.",
        [WorkerNoticeId.ReleaseFeedUnreadable] = "the feed could not be read (offline, timed out or invalid metadata).",
        [WorkerNoticeId.ReleaseVersionInvalid] = "the release or build version is invalid.",
        [WorkerNoticeId.ReleaseNoneEligible] = "No eligible published release is available.",
        [WorkerNoticeId.PortalScreenshotRefused] = "The desktop portal refused the screenshot",
        [WorkerNoticeId.FileChooserNotOpened] = "The desktop file chooser did not open",
        [WorkerNoticeId.FileChooserIncomplete] = "The desktop file chooser could not complete",
        [WorkerNoticeId.FileChooserSelectionInvalid] = "The chooser returned no single local file",
        [WorkerNoticeId.SessionBusMissing] = "No session bus",
        [WorkerNoticeId.FileManagerNotOpened] = "The file manager did not open the folder",
        [WorkerNoticeId.FolderNotOpened] = "The folder could not be opened",
        [WorkerNoticeId.FallbackChooserInvalid] = "Fallback file chooser returned no valid answer",
        [WorkerNoticeId.SettingsCanceled] = "Settings canceled",
        [WorkerNoticeId.AboutCanceled] = "About canceled",
        [WorkerNoticeId.ShapeClipboardFormatUnsupported] = "The clipboard shape format is not supported",
        [WorkerNoticeId.ShapeClipboardDamaged] = "The clipboard contains damaged shapes or image assets",
        [WorkerNoticeId.ShapeClipboardObjectLimit] = "Selection exceeds the clipboard object limit",
        [WorkerNoticeId.ShapeClipboardByteLimit] = "Selection exceeds the clipboard byte limit",
        [WorkerNoticeId.ClipboardSingleLocalImageRequired] = "Copy exactly one local image file to paste it",
        [WorkerNoticeId.ReviewCanvasNative] = "Canvas · Native output",
        [WorkerNoticeId.ReviewCanvasBuffer] = "Canvas · Buffer resolution",
        [WorkerNoticeId.ReviewAnnotatedNative] = "Annotated screen · Native output",
        [WorkerNoticeId.ReviewAnnotatedBuffer] = "Annotated screen · Buffer resolution",
        [WorkerNoticeId.ReviewRegion] = "Region capture",
        [WorkerNoticeId.ReviewRegionDrawings] = "Region capture with drawings",
        [WorkerNoticeId.ScreenshotUnavailable] = "Screenshot unavailable",
        [WorkerNoticeId.ScreenshotIncomplete] = "The screenshot is incomplete or does not match the expected native size",
        [WorkerNoticeId.CaptureDisplayBusy] = "A previous display capture is still finishing",
        [WorkerNoticeId.CaptureDisplayChanged] = "The selected display changed or is no longer available",
        [WorkerNoticeId.CaptureTargetClosed] = "Windows closed the selected capture target",
        [WorkerNoticeId.CaptureDeviceLost] = "The graphics device stopped responding during capture",
        [WorkerNoticeId.CaptureFrameUnusable] = "Windows returned a blank, protected, or unusable capture",
        [WorkerNoticeId.CaptureWindowsNotExcluded] = "The app could not remove its windows from the capture",
        [WorkerNoticeId.CaptureRegionAlignmentRequired] = "Region capture needs a full drawing overlay on the selected display",
        [WorkerNoticeId.ScreenshotEmpty] = "The screenshot is empty",
        [WorkerNoticeId.PdfEmpty] = "The PDF is empty",
        [WorkerNoticeId.ScreenshotNamesExhausted] = "All screenshot collision names are already taken",
        [WorkerNoticeId.PdfNamesExhausted] = "All PDF collision names are already taken",
        [WorkerNoticeId.ScreenshotCopied] = "Copied screenshot",
        [WorkerNoticeId.ScreenshotCopyFailed] = "Clipboard copy failed; any saved file was retained",
        [WorkerNoticeId.DirectCaptureUnavailable] = "Direct capture is unavailable",
        [WorkerNoticeId.RegionUsesOverlayPicker] = "A region is picked in the overlay",
        [WorkerNoticeId.ActiveWindowNotLocated] = "The active window could not be located in logical coordinates",
        [WorkerNoticeId.ScreenCaptureInexact] = "The screen could not be captured exactly",
        [WorkerNoticeId.FreezeDirectUnavailable] = "The compositor offers no direct capture",
        [WorkerNoticeId.FreezeReadInexact] = "The read was not exact",
        [WorkerNoticeId.DesktopBackgroundUnavailable] = "The desktop background could not be captured",
        [WorkerNoticeId.PortalDesktopLayoutUnknown] = "The portal image does not match the desktop layout; zoom and screen text are unavailable",
        [WorkerNoticeId.PortalZoomLowerResolution] = "Zoomed image is lower resolution than the screen",
        [WorkerNoticeId.DesktopBackgroundTimeout] = "Desktop background capture timed out",
        [WorkerNoticeId.FrozenExportUnreliable] = "Frozen zoom image cannot be exported reliably. Leave zoom and export again.",
        [WorkerNoticeId.FrozenCaptureUnreliable] = "Frozen zoom image cannot be captured reliably. Leave zoom and capture again.",
        [WorkerNoticeId.DesktopEncodeFailed] = "Desktop capture could not be encoded",
        [WorkerNoticeId.ExportDesktopMismatch] = "Desktop capture did not match the expected raster",
        [WorkerNoticeId.MissingSceneImage] = "Image missing — Retry or remove the scene",
        [WorkerNoticeId.MissingObjectImage] = "Image missing — Retry or remove the object",
        [WorkerNoticeId.ExportSceneGone] = "A scene to export is gone",
        [WorkerNoticeId.JpegTooManyBytes] = "Image not added: the JPEG exceeds the 32 MiB limit",
        [WorkerNoticeId.JpegDamaged] = "Image not added: the JPEG file is damaged or incomplete",
        [WorkerNoticeId.PngAnimated] = "Image not added: animated PNGs are not supported",
        [WorkerNoticeId.PngIncomplete] = "Image not added: the PNG file is incomplete",
        [WorkerNoticeId.PngTooManyBytes] = "Image not added: the PNG exceeds the 32 MiB limit",
        [WorkerNoticeId.ImageTooLarge] = "Image not added: the image exceeds the 16 megapixel or 16384 pixel edge limit",
        [WorkerNoticeId.ImageNotPng] = "Image not added: choose a PNG file",
        [WorkerNoticeId.ImageNotUpright] = "Image not added: save the image upright before importing it",
        [WorkerNoticeId.PngUnsupported] = "Image not added: this PNG encoding is not supported",
        [WorkerNoticeId.PngDamaged] = "Image not added: the PNG file is damaged or invalid",
        [WorkerNoticeId.ImageReadFailed] = "Image not added: the selected image could not be read within the per-image limit",
        [WorkerNoticeId.PortalCaptureFailed] = "The desktop portal could not capture the screen",
        [WorkerNoticeId.PortalScreenshotEmpty] = "The desktop portal returned an empty screenshot",
        [WorkerNoticeId.PortalScreenshotNotLocal] = "The desktop portal returned no local screenshot",
        [WorkerNoticeId.CaptureCanceled] = "Capture canceled",
        [WorkerNoticeId.SelectionImageCopied] = "Selection image copied",
        [WorkerNoticeId.ClipboardTextMissing] = "The clipboard holds no text that can be pasted",
        [WorkerNoticeId.ClipboardTextTooLarge] = "The clipboard text exceeds the size limit",
        [WorkerNoticeId.SystemClipboardBusy] = "The system clipboard is busy",
        [WorkerNoticeId.ClipboardPublicationUncertain] = "Clipboard copy may have completed. Check the clipboard before trying again.",
        [WorkerNoticeId.ClipboardCopyFailed] = "The clipboard copy failed; try again",
        [WorkerNoticeId.SelectionCopyFailed] = "The selection image could not be copied",
        [WorkerNoticeId.ClipboardPasteUnavailable] = "The clipboard holds nothing Wayscriber can paste",
        [WorkerNoticeId.ImageInsertFailed] = "This image could not be inserted",
        [WorkerNoticeId.ImportFailed] = "PNG import failed",
        [WorkerNoticeId.OriginalSessionBusy] = "The original session is active in another Wayscriber instance",
        [WorkerNoticeId.OriginalImageMissing] = "The original image asset is still missing or damaged",
        [WorkerNoticeId.RestoredImageMismatch] = "The restored image does not match its saved metadata",
        [WorkerNoticeId.ImportCanceled] = "Import canceled",
        [WorkerNoticeId.PageImageUnavailable] = "This page has no image to retry",
        [WorkerNoticeId.SettingsClosed] = "Settings closed",
        [WorkerNoticeId.AboutClosed] = "About closed",
        [WorkerNoticeId.CaptureFolderOpened] = "Capture folder opened",
        [WorkerNoticeId.AboutCompanionMissing] = "About companion is missing from this application bundle",
        [WorkerNoticeId.SettingsCompanionMissing] = "The Settings app is missing from this application bundle",
        [WorkerNoticeId.DesktopCaptureMismatch] = "Desktop capture did not match this output; no redaction was added",
        [WorkerNoticeId.DesktopCaptureFailed] = "Desktop background capture failed",
        [WorkerNoticeId.DesktopFreezeBusy] = "Desktop freeze is busy; try again",
        [WorkerNoticeId.DesktopDecodeFailed] = "Desktop capture could not be decoded",
        [WorkerNoticeId.FrozenScreenMissing] = "The frozen screen is no longer available",
        [WorkerNoticeId.FrozenScreenUnreadable] = "The frozen screen could not be read",
        [WorkerNoticeId.FrozenScreenCropFailed] = "The frozen screen could not be cropped",
        [WorkerNoticeId.CapturedImageInsertFailed] = "The captured image could not be inserted",
        [WorkerNoticeId.ScreenColorUnavailable] = "Screen colour picking is unavailable",
        [WorkerNoticeId.ClipboardReadFailed] = "The clipboard could not be read",
        [WorkerNoticeId.ClipboardPngMissing] = "The clipboard holds no usable PNG image",
        [WorkerNoticeId.RecognitionNoPixels] = "That selection has no screen pixels",
        [WorkerNoticeId.RecognitionEngineMissing] = "Install Tesseract to copy text from the screen",
        [WorkerNoticeId.RecognitionLanguageDataUnavailable] = "Tesseract language data is missing for the selected text languages",
        [WorkerNoticeId.RecognitionRegionTooLarge] = "Select a smaller area to copy text from the screen",
        [WorkerNoticeId.RecognitionTimeout] = "Text recognition timed out",
        [WorkerNoticeId.RecognitionTooMuchText] = "That region has too much text to copy",
        [WorkerNoticeId.RecognitionClipboardFailed] = "The text was read, but copying it failed; copying needs wl-clipboard",
        [WorkerNoticeId.RecognitionFailed] = "Text recognition failed",
        [WorkerNoticeId.TooManyOperations] = "Too many operations are already in progress",
        [WorkerNoticeId.OperationCanceled] = "Operation canceled",
        [WorkerNoticeId.OperationTimeout] = "Operation timed out",
        [WorkerNoticeId.OperationFailed] = "Operation failed; the drawing was retained",
        [WorkerNoticeId.PngExportFailed] = "PNG export failed",
        [WorkerNoticeId.PdfExportFailed] = "PDF export failed",
        [WorkerNoticeId.SvgExportFailed] = "SVG export failed",
        [WorkerNoticeId.SvgPagesKept] = "SVG export stopped: {0}. The pages already saved stay in {1}: {2}",
        [WorkerNoticeId.ExportNameTaken] =
            "Another file appeared under the chosen name during the export and was not replaced. Export again and choose another name.",
        [WorkerNoticeId.FfmpegMissing] = "Install ffmpeg to save a replay",
        [WorkerNoticeId.VideoEncoderMissing] =
            "The installed ffmpeg has no H.264 encoder, such as libx264, to make an MP4. Save the replay as a GIF, or install an ffmpeg that has one.",
        [WorkerNoticeId.RecorderMissing] = "Install gpu-screen-recorder to record the screen",
        [WorkerNoticeId.RecordingCancelled] = "Recording cancelled",
        [WorkerNoticeId.RecordingFinishedEmpty] = "The recording has nothing in it",
        [WorkerNoticeId.PopplerMissing] = "Install Poppler, for pdftoppm and pdfinfo, to import a PDF",
        [WorkerNoticeId.PdfPasswordProtected] = "This PDF is password protected",
        [WorkerNoticeId.PdfDamaged] = "This PDF could not be read",
        [WorkerNoticeId.SessionOperationCanceled] = "Session operation canceled",
        [WorkerNoticeId.OpenSessionCanceled] = "Open session canceled",
        [WorkerNoticeId.CurrentSessionSaveFailed] = "Current session could not be saved",
        [WorkerNoticeId.DirectOverlayHidden] = "The overlay is not shown",
        [WorkerNoticeId.DirectOverlayClosed] = "The overlay closed",
        [WorkerNoticeId.DirectBusy] = "Another direct capture is running",
        [WorkerNoticeId.AcquisitionStopping] = "Another acquisition is still stopping",
        [WorkerNoticeId.ScreenshotFormatUnsupported] = "Screenshot format must be PNG or JPEG",
        [WorkerNoticeId.AcquisitionCanceled] = "Acquisition canceled before its transparent frame",
        [WorkerNoticeId.RecordingSavedUnconfirmed] = "Recording saved, but the folder could not be confirmed on disk.",
        [WorkerNoticeId.RecordingSavedUnconfirmedCopyKept] =
            "Recording saved, but the folder could not be confirmed on disk. A copy is kept and will be offered again.",
        [WorkerNoticeId.ReplaySavedUnconfirmed] = "Replay saved, but the folder could not be confirmed on disk.",
        [WorkerNoticeId.DamagedCopiesDeleted] = "The listed damaged copies were deleted. Unused images were collected.",
        [WorkerNoticeId.DamagedCopyImagesKept] = "The listed damaged copies were deleted. Some images remain because cleanup could not finish.",
        [WorkerNoticeId.DamagedCopiesDeleteFailed] = "Cleanup did not finish; some copies or images may remain. Review them again.",
        [WorkerNoticeId.DamagedCopyDeletionUnconfirmed] = "Cleanup could not be confirmed; copies or images may remain or return after a crash.",
        [WorkerNoticeId.ProcessExit] = "exit {0}"
    };
}
