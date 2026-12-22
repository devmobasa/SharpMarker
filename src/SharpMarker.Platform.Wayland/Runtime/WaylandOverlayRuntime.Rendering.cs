using System.Diagnostics;
using global::Wayland;
using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Rendering;
using SkiaSharp;

namespace SharpMarker.Platform.Wayland;

public sealed partial class WaylandOverlayRuntime
{
    private void Paint( ) => _toolbarPresenter.Paint( Toolbar );

    /// <summary>
    /// The toolbar's monitor: the controller's frame, the keyboard, the input area and the pointer, and a capture's transparent and
    /// restoring commits with their presentation feedback. A resize gives the controller the new size and runs what waits for the first
    /// frame again.
    /// </summary>
    private sealed class ToolbarPresenter( WaylandOverlayRuntime owner )
        : HostPresenter( owner._connection, owner._options, owner._logger, owner.RequestFrame, owner._time, holds: true )
    {
        /// <summary>What an abandoned frame settles, made once instead of for each frame the toolbar submits.</summary>
        private Action? _abandoned;

        /// <summary>How long the frame being submitted took to paint.</summary>
        private double _elapsed;

        /// <summary>The acquisition whose transparent frame is being submitted.</summary>
        private OperationId? _hiding;

        /// <summary>The acquisition whose restore is the frame being submitted.</summary>
        private OperationId? _restoring;

        /// <summary>Whether the transparent frame being submitted asked for presentation feedback.</summary>
        private bool _feedback;

        /// <summary>What runs once the frame being submitted is drawn.</summary>
        private Action? _shown;

        protected override bool Hiding => owner._capture.Suppressed;

        protected override bool TryBeginFrame( OverlayHost host ) => owner.CanPaint &&
                                                                     !(owner._sharpEffects.Count > 0 && host.Surface.Frames.HasCallback) &&
                                                                     host.Surface.Frames.TryScheduleRender( ) &&
                                                                     EnsureChain( host );

        /// <summary>A rejected configure must not poison a working chain or cause repeated allocation attempts.</summary>
        protected override void ChainRefused( OverlayHost host, Exception error )
        {
            owner._logger.LogWarning( error, "Unable to replace display buffers; keeping the previous buffer chain." );
            owner._controller.ReportPlatformNotice( PlatformNoticeId.ResizeFailed );
            if ( host.Buffers is null )
            {
                owner.RequestExit( OverlayExitReason.BuffersUnavailable );
            }
        }

        protected override void ChainReplaced( OverlayHost host, uint? previousUnits )
        {
            if ( previousUnits is { } units && units != host.Raster.Units )
            {
                owner._controller.ReportPlatformNotice( PlatformNoticeId.ScaleChanged );
            }

            // A resize can end a ruler or a capture, and their cursor and cancellations still have to reach the seat and the owner.
            owner.Perform( owner._controller.ResizeViewport( new( host.Raster.Width, host.Raster.Height ), owner._monitors.ActiveOffset ) );
            owner.SynchronizeText( );
            owner._beforeShown?.Invoke( );
        }

        protected override FrameResult Render( OverlayHost host, SKBitmap bitmap, bool transparent )
        {
            owner.TracePhase( LocalNames.RenderStart );
            var started = Stopwatch.GetTimestamp( );
            var result = owner.RenderFrame( bitmap, host.Raster.Units, transparent );
            _elapsed = Stopwatch.GetElapsedTime( started ).TotalMilliseconds;

            owner.TracePhase( LocalNames.RenderEnd );

            return result;
        }

        protected override void Prepare( OverlayHost host, bool transparent )
        {
            // Passthrough and the area that takes input are double-buffered, so this commit applies them with what it shows.
            host.Surface.Keyboard( owner.KeyboardMode( ) );
            host.Surface.InputArea = owner._controller.InputArea;
            host.Surface.ApplyRegions( !transparent && owner._controller.IsOpaque );
            owner._seat.HideCursor( transparent || owner._capture.PointerHidden );
            _hiding = transparent ? owner._capture.HidingOperation : null;
            _restoring = transparent ? null : owner._capture.TakeRestore( );
            _feedback = false;
            _shown = owner.TakeShownFrameAction( transparent );
        }

        protected override bool WantsCallback( bool transparent ) => owner.NeedsFrameCallback( transparent, _shown );

        protected override WlCallback.IEvents CallbackEvents( OverlayHost host, WlCallback callback, long token, bool transparent ) =>
            new FrameEvents( owner, this, host, callback, token, _hiding, transparent ? null : owner._capture.PendingRestore, _shown,
                owner._capture.NextCommit );

        /// <summary>The transparent commit's feedback gates the acquisition; a restore commit's only feeds the capture trace.</summary>
        protected override void Committing( )
        {
            if ( _hiding is { } hidden )
            {
                _feedback = owner._capture.RequestFeedback( hidden, true );
            }
            else if ( _restoring is { } restored && owner.Tracing )
            {
                owner._capture.RequestFeedback( restored, false );
            }
        }

        protected override void Submitted( OverlayHost host, BufferChain.Slot slot, FrameResult result, bool transparent )
        {
            owner.TracePhase( LocalNames.Commit );
            owner._capture.ToolbarCommitted( );
            if ( _hiding is { } operation )
            {
                owner.TraceCapture( LocalNames.HiddenCommit, operation );
                owner._capture.Submitted( operation, _feedback );
            }
            else if ( _restoring is { } restoredOperation )
            {
                owner.TraceRestored( restoredOperation );
                owner.TraceCapture( LocalNames.RestoreCommit, restoredOperation );
            }

            if ( !transparent && !owner._seen )
            {
                // The first frame that shows the overlay, with the freeze it restores, if any.
                owner._seen = true;
                owner._beforeShown = null;
                owner.TraceCapture( LocalNames.FirstShown, _restoring ?? default );
            }

            owner._shownTransition = !transparent && owner._renderedTransition;
            if ( !transparent )
            {
                owner.FrameDrawn?.Invoke( _elapsed, host.Surface.RefreshHz );
                owner._controller.FrameShown( );
            }

            host.Shown = transparent ? null : (host.Buffers, slot.Buffer.Bitmap, host.Raster.Units / ( float ) OverlayHost.ScaleUnitsPerInteger);
            owner.LogFrame( _elapsed, result );
        }

        /// <summary>A restore waiting for the abandoned frame's callback is settled, as that callback will not come.</summary>
        protected override Action Abandoned => _abandoned ??= owner._capture.AbandonRestoreWait;
    }
}

file static class LocalNames
{
    internal const string Commit = "commit";

    internal const string FirstShown = "first_shown";

    internal const string HiddenCommit = "hidden_commit";

    internal const string RenderEnd = "render_end";

    internal const string RenderStart = "render_start";

    internal const string RestoreCommit = "restore_commit";
}
