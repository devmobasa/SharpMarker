using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewCanvas : Control, IDisposable
{
    private readonly PreviewSession _session;

    internal PreviewCanvas( PreviewSession session, IPreviewClipboard? clipboard = null, IPreviewComposition? composition = null )
    {
        _session = session;
        _clipboard = clipboard ?? new PreviewMemoryClipboard( );
        _session.ClipboardRequested += StartClipboard;
        _session.DebugTextRequested = WriteTextAsync;
        _session.RecognitionTextRequested = WriteTextAsync;
        _session.DiagnosticsRequested = DescribeRendering;
        _session.OperationChanged += RequestFrame;
        _session.Profile.LanguageChanged += RequestFrame;
        _sampleComposition = composition ?? new PreviewComposition( );
        _session.SampleFrameRequested = PrepareSampleFrameAsync;
        TextInputMethodClientRequested += ProvideTextInputClient;
    }

    private WriteableBitmap? _bitmap;

    private IDisposable? _deadline;

    private bool _scheduled;

    private bool _disposed;

    private bool _paused = true;

    private bool _cancelingInput;

    private long _presentationEpoch;

    private long _showingGeneration;

    private bool _freshShowingFrame;

    private readonly TaskCompletionSource<string> _backendRendered = new( TaskCreationOptions.RunContinuationsAsynchronously );

    internal Task<string> BackendRendered => _backendRendered.Task;

    internal bool Drawing { get; set; } = true;

    internal void SetDrawingReady( bool drawing )
    {
        Drawing = drawing;
        var preferences = _session.Preferences;
        if ( drawing && preferences.ReleaseNotice is { } release && preferences.Onboarding?.LastNotifiedRelease != release )
        {
            _session.Apply( _session.Controller.OfferInstalledRelease( release ) );
        }
    }

    private bool CanAcceptInput => Drawing && !_disposed && !_paused && !_cancelingInput;

    internal event Action? InputCancellationRequested;

    private PreviewKeys Keys { get; } = new( );

    internal event Action<PreviewFrameMetrics>? FramePresented;

    internal event Action? FrameCopied;

    internal event Action<PreviewFrame>? ShowingFrameComposed;

    internal WriteableBitmap? Bitmap => _bitmap;

    internal long PointerEvents { get; private set; }

    internal long PointerSamples { get; private set; }

    internal bool HasDeadline => _deadline is not null;

    public override void Render( DrawingContext context )
    {
        if ( _disposed )
        {
            return;
        }

        if ( _bitmap is { } bitmap )
        {
            // Bitmap source rectangles use pixels; Bounds and pointer positions use logical units.
            context.DrawImage( bitmap, new Rect( 0, 0, bitmap.PixelSize.Width, bitmap.PixelSize.Height ), new Rect( Bounds.Size ) );
        }

        if ( !_backendRendered.Task.IsCompleted )
        {
            context.Custom( new BackendProbe( new Rect( Bounds.Size ), _backendRendered ) );
        }
    }

    internal bool RefuseTourFileAction( )
    {
        if ( !_session.Controller.RefuseTourFileAction( ) )
        {
            return false;
        }

        RequestFrame( );

        return true;
    }

    /// <summary>Refuses the file actions of the panel and the menu while a paste runs: they hide the overlay, which would cancel the paste.</summary>
    internal bool RefuseFileActionDuringPaste( )
    {
        var controller = _session.Controller;
        if ( !controller.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) )
        {
            return false;
        }

        controller.Tell( controller.UiText.SessionActions.FinishTheCurrentOperationFirst );
        RequestFrame( );

        return true;
    }

    internal void RequestFrame( )
    {
        if ( _disposed )
        {
            return;
        }

        RefreshTextInput( );
        if ( _scheduled || _paused )
        {
            return;
        }

        _scheduled = true;
        var epoch = _presentationEpoch;
        Dispatcher.UIThread.Post( ( ) => Present( epoch ), DispatcherPriority.Render );
    }

    internal void CancelInput( bool cancelClipboard = true )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( _disposed || _cancelingInput )
        {
            return;
        }

        _cancelingInput = true;
        try
        {
            Keys.CancelFocus( );
            ResetTextInput( );
            _displayInput?.ResetPointer( );
            var pointer = _pointer;
            _pointer = null;
            pointer?.Capture( null );
            _session.CancelInput( cancelClipboard );
        }
        finally
        {
            _cancelingInput = false;
        }

        RequestFrame( );
    }

    internal void Pause( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( _disposed )
        {
            return;
        }

        _paused = true;
        _presentationEpoch++;
        _scheduled = false;
        _deadline?.Dispose( );
        _deadline = null;
        CancelInput( );
        _session.Suspend( );
        RefreshTextInput( );
    }

    internal void Suppress( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        _session.PauseImageDecodes( );
        _paused = true;
        _presentationEpoch++;
        _scheduled = false;
        _deadline?.Dispose( );
        _deadline = null;
        CancelInput( cancelClipboard: false );
        RefreshTextInput( );
    }

    internal void Resume( )
    {
        if ( _disposed )
        {
            return;
        }

        _paused = false;
        RequestFrame( );
    }

    internal void PrepareShowing( long generation )
    {
        _session.Apply( _session.Controller.BeginOnboardingShowing( ) );

        _showingGeneration = generation;
        _freshShowingFrame = true;
        _presentationEpoch++;
        _scheduled = false;
        RequestFrame( );
    }

    public void Dispose( )
    {
        Dispatcher.UIThread.VerifyAccess( );
        if ( _disposed )
        {
            return;
        }

        Pause( );
        _disposed = true;
        Drawing = false;
        _session.ClipboardRequested -= StartClipboard;
        _session.DebugTextRequested = null;
        _session.RecognitionTextRequested = null;
        _session.DiagnosticsRequested = null;
        _session.OperationChanged -= RequestFrame;
        _session.Profile.LanguageChanged -= RequestFrame;
        _session.SampleFrameRequested = null;
        RefreshTextInput( );
        _deadline?.Dispose( );
        _bitmap?.Dispose( );
        _bitmap = null;
        DisposeCursor( );
        _session.Dispose( );
    }

    private unsafe void Present( long epoch )
    {
        if ( epoch != _presentationEpoch )
        {
            return;
        }

        _scheduled = false;
        var renderScale = TopLevel.GetTopLevel( this )?.RenderScaling ?? 1;
        var scale = ( float ) renderScale;
        var size = new Size2( ( float ) Bounds.Width, ( float ) Bounds.Height );
        // A canvas under one device pixel wide or high has no raster to compose or show, as an empty one has none.
        if ( _disposed || _paused || !IsEffectivelyVisible || !PreviewOutputPresentation.HasRaster( size, scale ) )
        {
            return;
        }

        _deadline?.Dispose( );
        _deadline = null;
        _session.Resize( size, scale );
        var target = _session.Target!;
        var initialize = _bitmap is null || _bitmap.PixelSize.Width != target.Width || _bitmap.PixelSize.Height != target.Height;
        if ( initialize )
        {
            _bitmap?.Dispose( );
            _bitmap = new( new PixelSize( target.Width, target.Height ), new Vector( LogicalDpi * scale, LogicalDpi * scale ),
                PixelFormat.Bgra8888, AlphaFormat.Premul );
        }

        var traceFrame = TraceStarted( );
        var composeStarted = Stopwatch.GetTimestamp( );
        var frame = _session.Render( );
        var compose = Stopwatch.GetElapsedTime( composeStarted );
        var copyStarted = Stopwatch.GetTimestamp( );
        var copied = CopyFrame( target, frame, initialize );

        var copy = Stopwatch.GetElapsedTime( copyStarted );
        TraceComposed( traceFrame, copied, compose, copy );
        FrameCopied?.Invoke( );
        var showingFrame = new PreviewFrame( _showingGeneration, Bounds.Size, renderScale );
        FramePresented?.Invoke( new( target.Width, target.Height, scale, frame.DeviceDamage, copied, compose, copy, PointerSamples, PointerEvents ) );
        if ( _disposed || _paused || epoch != _presentationEpoch )
        {
            return;
        }

        if ( copied > 0 || _freshShowingFrame )
        {
            _freshShowingFrame = false;
            InvalidateVisual( );
            TraceInvalidated( traceFrame );
            _session.Controller.FrameShown( );
        }

        ShowingFrameComposed?.Invoke( showingFrame );
        if ( _disposed || _paused || epoch != _presentationEpoch )
        {
            return;
        }

        ArmDeadline( epoch );
    }

    private unsafe long CopyFrame( SKBitmap target, FrameResult frame, bool initialize )
    {
        if ( !initialize && frame.DeviceDamage is null )
        {
            return 0;
        }

        using var buffer = _bitmap!.Lock( );
        var pixels = new Span<byte>( buffer.Address.ToPointer( ), buffer.RowBytes * buffer.Size.Height );

        return DamageCopy.CopyRegions( target.GetPixelSpan( ), target.RowBytes, pixels, buffer.RowBytes,
            target.Width, target.Height, frame.DeviceDamage, frame.Regions, initialize );
    }

    private void ArmDeadline( long epoch )
    {
        if ( _session.Controller.NextDelay( ) is { } delay )
        {
            _deadline = DispatcherTimer.RunOnce( ( ) =>
            {
                if ( _disposed || _paused || epoch != _presentationEpoch )
                {
                    return;
                }

                _session.Handle( new Tick( _session.Now ) );
                RequestFrame( );
            }, delay > TimeSpan.Zero ? delay : TimeSpan.FromMilliseconds( MinimumTickMs ) );
        }
    }

    private const double LogicalDpi = 96;

    private const int MinimumTickMs = 1;
}

internal readonly record struct PreviewFrame( long Generation, Size Size, double Scale );
