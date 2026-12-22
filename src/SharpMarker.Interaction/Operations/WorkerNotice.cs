using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
namespace SharpMarker.Interaction.Operations;

/// <summary>Language-independent feedback carried from a worker to its owner.</summary>
public abstract record WorkerNotice
{
    public abstract string Format( UiText text );

    /// <summary>Invariant diagnostic formatting, for logs and compatibility readers; display owners pass their selected text to Format.</summary>
    public string Diagnostic => WorkerDiagnosticText.Describe( this );

    protected internal virtual string FormatDiagnostic( UiText text ) => Format( text );

    public static implicit operator WorkerNotice( WorkerNoticeId kind ) => new FixedWorkerNotice( kind );

}

/// <summary>Untranslated detail supplied by an external process or exception, never an application-authored display message.</summary>
public sealed record DiagnosticWorkerNotice( string Detail ) : WorkerNotice
{
    public override string Format( UiText text ) => Detail;
}

public sealed record FixedWorkerNotice( WorkerNoticeId Kind ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.Messages[Kind];
}

internal sealed record CommandRefusalNotice( Func<UiText, string> Describe ) : WorkerNotice
{
    public override string Format( UiText text ) => Describe( text );
}

public sealed record MarkdownCopiedNotice( int ItemCount ) : WorkerNotice
{
    public override string Format( UiText text )
    {
        var key = ItemCount == 1 ? MarkdownTextKey.CopiedOne : MarkdownTextKey.CopiedMany;

        return string.Format( text.CommandPanel.Markdown[key], ItemCount );
    }
}

public sealed record RecognitionLanguageMissingNotice( string Languages ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.RecognitionLanguageMissing( Languages );
}

public sealed record ImportImageFailedNotice( WorkerNotice Error ) : WorkerNotice
{
    public override string Format( UiText text ) => text.AppNotices.ImportImageFailed( Error.Format( text ) );
}

public sealed record OpenSessionFailedNotice( WorkerNotice Error ) : WorkerNotice
{
    public override string Format( UiText text ) => text.AppNotices.OpenSessionFailed( Error.Format( text ) );
}

public sealed record SessionNotOpenedNotice( string Error ) : WorkerNotice
{
    public override string Format( UiText text ) => text.AppNotices.SessionNotOpened( Error );
}

public sealed record AnnotatedCaptureUnavailableNotice( WorkerNotice Reason ) : WorkerNotice
{
    public override string Format( UiText text ) => text.AppNotices.AnnotatedCaptureUnavailable( Reason.Format( text ) );
}

/// <summary>The exact image an attempted operation could not read, independent of selection at delivery.</summary>
public sealed record MissingImageNotice( SceneId Scene, AssetId Asset, ShapeId? Shape = null ) : WorkerNotice
{
    public override string Format( UiText text ) => text.Workers.Messages[Shape is null ? WorkerNoticeId.MissingSceneImage : WorkerNoticeId.MissingObjectImage];
}

public enum WorkerNoticeId
{
    FeatureUnavailable,
    KeyboardEmergencyKeys,
    KeyboardFallback,
    KeyboardPreviousLayout,
    NoDirectCaptureReason,

    ImageImportUnavailable,
    SessionOperationUnavailable,
    PageImageReloadUnavailable,

    SessionDurabilityWarning,
    SessionConflictSaved,
    VisualBlur,
    VisualPixelate,

    NativeCaptureDisabled,
    NativeCaptureUnavailable,
    NativeCaptureOutputChanged,
    NativeCaptureOverlayClosed,
    NativeCaptureTimeout,
    NativeCaptureNoOutput,
    NativeShmUnsupported,
    NativeTransformUnknown,
    NativeBufferSizeInvalid,
    NativeBufferStrideInvalid,
    NativeSessionStopped,
    NativeFrameFailed,
    NativeAttemptTimeout,
    CaptureSessionBusMissing,

    UpdateSourceRevisionMissing,
    UpdateSourceCheckoutMissing,
    UpdateDisabled,
    UpdateNoMain,
    ReleaseUrlInvalid,
    ReleaseDocumentEmpty,
    ReleaseFeedUnreadable,
    ReleaseVersionInvalid,
    ReleaseNoneEligible,
    PortalScreenshotRefused,

    FileChooserNotOpened,
    FileChooserIncomplete,
    FileChooserSelectionInvalid,
    SessionBusMissing,
    FileManagerNotOpened,
    FolderNotOpened,
    FallbackChooserInvalid,
    SettingsCanceled,
    AboutCanceled,
    ShapeClipboardFormatUnsupported,
    ShapeClipboardDamaged,
    ShapeClipboardObjectLimit,
    ShapeClipboardByteLimit,
    ClipboardSingleLocalImageRequired,

    ReviewCanvasNative,
    ReviewCanvasBuffer,
    ReviewAnnotatedNative,
    ReviewAnnotatedBuffer,
    ReviewRegion,
    ReviewRegionDrawings,

    ScreenshotUnavailable,
    ScreenshotIncomplete,
    CaptureDisplayBusy,
    CaptureDisplayChanged,
    CaptureTargetClosed,
    CaptureDeviceLost,
    CaptureFrameUnusable,
    CaptureWindowsNotExcluded,
    CaptureRegionAlignmentRequired,
    ScreenshotEmpty,
    PdfEmpty,
    ScreenshotNamesExhausted,
    PdfNamesExhausted,
    ScreenshotCopied,
    ScreenshotCopyFailed,
    DirectCaptureUnavailable,
    RegionUsesOverlayPicker,
    ActiveWindowNotLocated,
    ScreenCaptureInexact,
    FreezeDirectUnavailable,
    FreezeReadInexact,
    DesktopBackgroundUnavailable,
    DesktopBackgroundTimeout,
    FrozenExportUnreliable,
    FrozenCaptureUnreliable,
    DesktopEncodeFailed,
    ExportDesktopMismatch,
    MissingSceneImage,
    MissingObjectImage,
    ExportSceneGone,
    JpegTooManyBytes,
    JpegDamaged,
    PngAnimated,
    PngIncomplete,
    PngTooManyBytes,
    ImageTooLarge,
    ImageNotPng,
    ImageNotUpright,
    PngUnsupported,
    PngDamaged,
    ImageReadFailed,
    PortalCaptureFailed,
    PortalScreenshotEmpty,
    PortalScreenshotNotLocal,
    CaptureCanceled,
    SelectionImageCopied,

    ClipboardTextMissing,
    ClipboardTextTooLarge,
    SystemClipboardBusy,
    ClipboardPublicationUncertain,
    ClipboardCopyFailed,
    SelectionCopyFailed,
    ClipboardPasteUnavailable,
    ImageInsertFailed,
    ImportFailed,
    OriginalSessionBusy,
    OriginalImageMissing,
    RestoredImageMismatch,
    ImportCanceled,
    PageImageUnavailable,
    SettingsClosed,
    AboutClosed,
    CaptureFolderOpened,
    AboutCompanionMissing,
    SettingsCompanionMissing,
    DesktopCaptureMismatch,
    DesktopCaptureFailed,
    DesktopFreezeBusy,
    DesktopDecodeFailed,
    FrozenScreenMissing,
    FrozenScreenUnreadable,
    FrozenScreenCropFailed,
    CapturedImageInsertFailed,
    ScreenColorUnavailable,
    ClipboardReadFailed,
    ClipboardPngMissing,
    RecognitionNoPixels,
    RecognitionEngineMissing,
    RecognitionLanguageDataUnavailable,
    RecognitionRegionTooLarge,
    RecognitionTimeout,
    RecognitionTooMuchText,
    RecognitionClipboardFailed,
    RecognitionFailed,
    TooManyOperations,
    OperationCanceled,
    OperationTimeout,
    OperationFailed,
    PngExportFailed,
    PdfExportFailed,
    SvgExportFailed,
    SvgPagesKept,
    FfmpegMissing,

    RecorderMissing,

    RecordingCancelled,

    RecordingFinishedEmpty,
    PopplerMissing,
    PdfPasswordProtected,
    PdfDamaged,
    SessionOperationCanceled,
    OpenSessionCanceled,
    CurrentSessionSaveFailed,
    DirectOverlayHidden,
    DirectOverlayClosed,
    DirectBusy,
    AcquisitionStopping,
    ScreenshotFormatUnsupported,
    AcquisitionCanceled,

    /// <summary>A recording was published, but the folder could not be confirmed on disk; its take held no video and is gone.</summary>
    RecordingSavedUnconfirmed,

    /// <summary>A muxed recording was published, but the folder could not be confirmed on disk; its take is kept and offered again.</summary>
    RecordingSavedUnconfirmedCopyKept,

    /// <summary>A replay was published, but the folder could not be confirmed on disk.</summary>
    ReplaySavedUnconfirmed,
    DamagedCopiesDeleted,
    DamagedCopyImagesKept,
    DamagedCopiesDeleteFailed,
    DamagedCopyDeletionUnconfirmed,
    ProcessExit,
    PortalDesktopLayoutUnknown,
    PortalZoomLowerResolution,
    ClipboardHelperMissing,
    NotificationHelperMissing,

    /// <summary>A name that was free when the save dialog returned was taken by another file before the export was saved; that file stays.</summary>
    ExportNameTaken,

    /// <summary>ffmpeg is installed but has no encoder that can make an MP4; a GIF needs none.</summary>
    VideoEncoderMissing
}
