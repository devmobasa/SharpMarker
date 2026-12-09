using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Capture;
using SharpMarker.Services.Clipboard;
using SharpMarker.Services.Recording;

namespace SharpMarker.App;

/// <summary>
/// What the capture coordinator is given beside the owner context: the session's persistence, whose retained snapshots its workers read,
/// the recorder made with the application, the shared image codec and the image decodes, which take the frozen desktop's pixels.
/// </summary>
internal sealed record CaptureSetup( SessionPersistence Persistence, ScreenRecording Recorder, ImageDecodeSlot Codec, ImageDecodeCoordinator Decodes,
    Func<Func<CancellationToken, Task<CaptureReportDetails>>>? ProblemReport = null );

/// <summary>
/// The overlay's captures on the owner thread: screenshots and the eyedropper, direct capture for workers, the acquisition that hides the
/// overlay behind its transparent frame and its dialog, the region picker's windows and crops, the frozen desktop and its PNGs, exports to
/// PNG, PDF, SVG and video, PDF import, text recognition and the screen recorder. It reaches the overlay shown through the application.
/// </summary>
internal sealed partial class CaptureCoordinator( OwnerContext context, CaptureSetup setup ) : IOwnerParticipant, IDisposable
{
    private readonly InteractionController _controller = context.Controller;

    private readonly OwnerCompletionQueue<OwnerResult> _completions = context.Completions;

    private readonly OperationWorkers _workers = context.Workers;

    private readonly ILogger _logger = context.Logger;

    private readonly TimeProvider _time = context.Time;

    private readonly LaunchOptions _launch = context.Launch;

    private readonly IOwnerHost _host = context.Host;

    private readonly SessionPersistence _persistence = setup.Persistence;

    private readonly ImageDecodeSlot _imageDecodeSlot = setup.Codec;

    private readonly ImageDecodeCoordinator _imageDecodes = setup.Decodes;

    /// <summary>The overlay shown now; null while hidden.</summary>
    private WaylandOverlayRuntime? Overlay => _host.Overlay;

    /// <summary>The clipboard deliveries write to, read from the application each time.</summary>
    private ClipboardService Clipboard => _host.Clipboard;

    /// <summary>
    /// The capture effects: exports, reviews, screen samples and reads, screenshots, the window list, the frozen desktop, region objects,
    /// the recorder and PDF import.
    /// </summary>
    public bool TryHandle( Effect effect )
    {
        switch ( effect )
        {
            case ExportCanvas export:
                Export( export );

                return true;
            case SaveBoardMarkdown markdown:
                SaveMarkdown( markdown );

                return true;
            case SavePdf pdf:
                SavePdf( pdf );

                return true;
            case SaveSvg svg:
                SaveSvg( svg );

                return true;
            case SaveReplay replay:
                SaveReplay( replay );

                return true;
            case StartReviewPreparation review:
                PrepareReview( review );

                return true;
            case PrepareRegionReview region:
                PrepareRegionReview( region );

                return true;
            case DeliverReview delivery:
                DeliverReviewCrop( delivery );

                return true;
            case PrepareReviewCuts cuts:
                _workers.Start( cuts, stop => ReviewCutPreparation.Prepare( cuts, stop ) );

                return true;
            case SampleScreen sample:
                Sample( sample );

                return true;
            case RecognizeText read:
                ReadText( read );

                return true;
            case CaptureScreen screenshot:
                new ScreenCaptures( context, this, _persistence, setup.ProblemReport ).Capture( screenshot );

                return true;
            case ListWindows list:
                ListPickerWindows( list );

                return true;
            default:
                return TryHandleFrozen( effect ) || TryHandleObjects( effect );
        }
    }

    /// <summary>The region picker's windows, direct capture requests and their abandonment, acquisition boundaries and the recorder's news.</summary>
    public bool TryHandle( OwnerResult result )
    {
        switch ( result )
        {
            case DirectCaptureRequest or DirectCaptureAbandoned or WindowsFound:
                HandleDirect( result );

                return true;
            case AcquisitionBoundary boundary:
                HandleAcquisitionBoundary( boundary );

                return true;
            case RecordingSignal signal:
                HandleRecording( signal );

                return true;
            default:
                return false;
        }
    }

    /// <summary>The frozen desktop the overlay holds now, which exports, the clipboard and the background decode read; null when none is.</summary>
    internal FrozenDesktop? FrozenAsset => _frozenAsset;

    /// <summary>Direct captures started while the application runs, across showings; diagnostics snapshots report it.</summary>
    internal int DesktopCaptures => _desktopCaptures;

    /// <summary>The latest window listing, which shutdown waits for; each listing ends within the IPC timeout.</summary>
    internal Task WindowWork => _windowWork;

    /// <summary>An operation was cancelled: its overlay capture ends, and so does the direct read of a pick, so neither falls back later.</summary>
    internal void Cancel( OperationId operation )
    {
        Overlay?.CancelCapture( operation );
        CancelSample( operation );
    }

    /// <summary>The overlay hid: an acquisition's dialog no longer holds it unmapped.</summary>
    internal void Hidden( ) => _acquisitionDialog = null;

    /// <summary>Shutdown ends a recording still running or starting, keeping its take.</summary>
    internal Task EndRecordingForShutdownAsync( ) => _recordingConditions.EndForShutdownAsync( );

    /// <summary>Shutdown cancels the frozen PNG encodes still waiting and waits up to <paramref name="budget"/> for the running one.</summary>
    internal void FinishFrozenPngs( TimeSpan budget ) => _frozenPngs.Finish( budget );

    public void Dispose( )
    {
        _recordingConditions.Close( );
        _frozenPngs.Dispose( );
    }

    /// <summary>The frozen desktop's effects: a freeze installed or cleared, and the toolbar's move to another monitor's tile.</summary>
    private bool TryHandleFrozen( Effect effect )
    {
        switch ( effect )
        {
            case CaptureBackground capture:
                FreezeDesktop( capture );

                return true;
            case InstallFrozenAsset frozen:
                _frozenAsset?.Retire( );
                _frozenAsset = new( frozen.Asset, frozen.Png, frozen.Pixels, _frozenPngs ) { Tiles = TilesOf( frozen.Tiles ) };
                if ( frozen.Pixels is { } pixels )
                {
                    _imageDecodes.InstallFrozen( frozen.Asset, pixels );
                }

                _imageDecodes.InstallFrozenTiles( frozen.Tiles );

                return true;
            case ClearFrozenAsset:
                _frozenAsset?.Retire( );
                _frozenAsset = null;
                _imageDecodes.ClearFrozenTiles( );

                return true;
            case SwitchFrozenDesktop switched:
                SwitchFrozenDesktop( switched.Asset );

                return true;
            default:
                return false;
        }
    }

    /// <summary>Region objects from the picker, the recorder and PDF import.</summary>
    private bool TryHandleObjects( Effect effect )
    {
        switch ( effect )
        {
            case CaptureRegionObject region:
                CaptureObject( region );

                return true;
            case InsertReviewedRegion region:
                InsertReviewedRegion( region );

                return true;
            case StartScreenRecording recording:
                StartRecording( recording );

                return true;
            case FinishScreenRecording finish:
                FinishRecording( finish );

                return true;
            case DiscardScreenRecording discard:
                _recordingConditions.Invalidate( );
                _recordingConditions.Track( Task.Run( ( ) => _recordingConditions.DiscardAsync( discard.Condition ) ) );

                return true;
            case AbandonScreenRecording:
                _recordingConditions.Invalidate( );
                _ = Task.Run( AbandonRecordingAsync );

                return true;
            case ImportPdfFile pdf:
                ImportPdf( pdf );

                return true;
            default:
                return false;
        }
    }
}
