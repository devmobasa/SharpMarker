using System.Collections.Immutable;
using System.Diagnostics;
using global::Wayland;
using Microsoft.Extensions.Logging;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Rendering;

namespace Wayscriber.Platform.Wayland;

/// <summary>
/// Painting the monitors other than the toolbar's. Each shows the board over its whole surface and everything placed on the canvas, at its
/// own place and scale, from the same nodes the toolbar's monitor paints, as the monitor policy chooses them; chrome, menus and handles
/// stay with the toolbar. While a capture hides the overlay, each shows one transparent frame, and the capture waits until every one has
/// been shown.
/// </summary>
public sealed partial class WaylandOverlayRuntime
{
    /// <summary>The nodes of the frame being painted, so every host paints the same frame; cleared before each painting pass.</summary>
    private ImmutableArray<DisplayNode>? _passNodes;

    /// <summary>The monitors taking part, as the arrangement chose them; one on a showing in Single.</summary>
    public int MonitorCount => _monitors.MonitorCount;

    /// <summary>
    /// The other monitors taking part, by output name: a freeze of every monitor reads each of them too, while the overlay is hidden on all of
    /// them, one showing a board among them, so the freeze has that monitor's own desktop wherever the toolbar goes.
    /// </summary>
    public IReadOnlyList<string> MonitorsElsewhere => _monitors.MonitorsElsewhere;

    /// <summary>The other monitors taking part, as a picture of all monitors reads them: each output's geometry as it was committed.</summary>
    public ImmutableArray<CaptureGeometry> OtherMonitorGeometries => _monitors.OtherMonitorGeometries;

    /// <summary>The other monitors taking part, with the viewport each shows the canvas in and the page each keeps of its own.</summary>
    public ImmutableArray<MonitorView> OtherMonitorViews => _monitors.OtherMonitorViews;

    /// <summary>A monitor other than the toolbar's keeps passthrough, and takes no input until the toolbar comes back.</summary>
    public bool PassesThroughElsewhere => _monitors.PassesThroughElsewhere;

    /// <summary>Another monitor has something to paint and nothing holds it back, so the loop does not wait.</summary>
    private bool MirrorsCanPaint
    {
        get
        {
            var mirrors = _monitors.Mirrors;
            for ( var index = 0; index < mirrors.Count; index++ )
            {
                if ( CanPaintMirror( mirrors[index] ) )
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Every monitor other than the toolbar's takes drawing again; its input region widens with its next frame.</summary>
    public void EndPassthroughElsewhere( ) => _monitors.EndPassthroughElsewhere( );

    private bool CanPaintMirror( OverlayHost host ) => IsMirrorDue( host, _capture.Suppressed ) && host is { WaitingBuffer: false } &&
                                                     !host.Surface.Frames.IsAwaitingFrameCallback && !IsMirrorChainRefused( host );

    /// <summary>The host's size could not get a chain and it has none to fall back on, so painting waits until the size changes.</summary>
    private static bool IsMirrorChainRefused( OverlayHost host ) => host is { Buffers: null, FailedRaster: not null };

    private ImmutableArray<DisplayNode> PassNodes( ) => _passNodes ??= _controller.Build( );

    private void PaintMirrors( )
    {
        _monitors.ReleaseDeparted( );
        var mirrors = _monitors.Mirrors;
        for ( var index = 0; index < mirrors.Count; index++ )
        {
            _mirrorPresenter.Paint( mirrors[index] );
        }
    }

    /// <summary>The time another monitor's frame took to paint, for measurements that read the debug log.</summary>
    private void LogMirrorFrame( OverlayHost host, double elapsed )
    {
        if ( _logger.IsEnabled( LogLevel.Debug ) )
        {
            _logger.LogDebug( "{MirrorFrame}", FormattableString.Invariant( $"[mirror] output={host.Surface.CaptureOutput?.Name} render_ms={elapsed:F4}" ) );
        }
    }

    /// <summary>Something changed, the surface can show it, and a capture is not already showing this monitor's transparent frame.</summary>
    private bool IsMirrorDue( OverlayHost host, bool hiding ) => host.Dirty &&
                                                                host.Surface is { CanPresent: true, Closed: false } &&
                                                                !ExitRequested &&
                                                                !(hiding && host.HoldsTransparentFrame);

    private FrameResult RenderMirror( OverlayHost host, SkiaSharp.SKBitmap bitmap )
    {
        // A monitor whose passthrough ended with a board says so in the quiet line this frame draws, not one frame later.
        _monitors.SettleMirrorPassthrough( host );
        if ( _monitors.Policy.OwnPageOf( host ) is { } page )
        {
            return RenderOwnPage( host, page, bitmap );
        }

        // A zoom belongs to the toolbar's monitor; the others stay at 100%, live, or over their own tile while every monitor is frozen.
        var viewport = _monitors.MirrorViewport( host, page: null );
        var nodes = _monitors.Policy.NodesElsewhere( host, PassNodes( ), viewport.Size, QuietStatusOf( host, page: null, viewport.Size ) );

        return host.Composer.Render( bitmap, nodes, viewport,
            host.Raster.Units / ( float ) OverlayHost.ScaleUnitsPerInteger,
            transientView: _controller.IsViewGestureActive, refreshHz: host.Surface.RefreshHz,
            forceFullTarget: host.Surface.NeedsAttachment || host.RestoreCaptureFrame );
    }

    /// <summary>The monitor's quiet status line: its output's name, the board and page it shows, and whether it passes input through.</summary>
    private DisplayNode? QuietStatusOf( OverlayHost host, SceneId? page, Size2 size ) =>
        host.Surface.CaptureOutput?.Name is { } name ? _controller.QuietStatus( name, page, host.PassesThrough, size ) : null;

    /// <summary>Another monitor that keeps its own page paints that page, its board and drawing, where the page is.</summary>
    private FrameResult RenderOwnPage( OverlayHost host, SceneId page, SKBitmap bitmap )
    {
        var viewport = _monitors.MirrorViewport( host, page );
        var nodes = _controller.PageNodes( page, viewport.Size );
        if ( QuietStatusOf( host, page, viewport.Size ) is { } quiet )
        {
            nodes = nodes.Add( quiet );
        }

        return host.Composer.Render( bitmap, nodes, viewport,
            host.Raster.Units / ( float ) OverlayHost.ScaleUnitsPerInteger,
            refreshHz: host.Surface.RefreshHz,
            forceFullTarget: host.Surface.NeedsAttachment || host.RestoreCaptureFrame );
    }

    /// <summary>
    /// The monitors other than the toolbar's: each paints its part of the canvas, or its own page, and takes input as its passthrough says.
    /// A transparent frame whose callback never came is let go of once the capture ends, so it cannot hold back the frame that restores.
    /// </summary>
    private sealed class MirrorPresenter( WaylandOverlayRuntime owner )
        : HostPresenter( owner._connection, owner._options, owner._logger, owner.RequestFrame, owner._time, holds: false )
    {
        protected override bool Hiding => owner._capture.Suppressed;

        protected override bool TryBeginFrame( OverlayHost host )
        {
            // A transparent frame whose callback never came must not hold back the frame that shows the overlay again. One that was shown
            // stays shown until a frame replaces it, so a capture that begins first counts it.
            var hiding = Hiding;
            if ( !hiding )
            {
                host.Surface.Frames.AbandonHiding( );
            }

            return owner.IsMirrorDue( host, hiding ) && EnsureChain( host ) && host.Surface.Frames.TryScheduleRender( );
        }

        protected override void ChainRefused( OverlayHost host, Exception error ) =>
            owner._logger.LogWarning( error, "Unable to make display buffers for another monitor." );

        protected override FrameResult Render( OverlayHost host, SKBitmap bitmap, bool transparent )
        {
            var started = Stopwatch.GetTimestamp( );
            var result = transparent ? TransparentFrame( bitmap ) : owner.RenderMirror( host, bitmap );
            owner.LogMirrorFrame( host, Stopwatch.GetElapsedTime( started ).TotalMilliseconds );

            return result;
        }

        protected override void Prepare( OverlayHost host, bool transparent )
        {
            owner._monitors.SettleMirrorPassthrough( host );
            host.Surface.InputArea = MonitorSpan.MirrorInput( host );
            host.Surface.ApplyRegions( !transparent && owner._monitors.Policy.IsOpaque( host ) );
        }

        protected override bool WantsCallback( bool transparent ) => true;

        protected override WlCallback.IEvents CallbackEvents( OverlayHost host, WlCallback callback, long token, bool transparent ) =>
            new MirrorFrameEvents( owner, this, host, callback, token, transparent );
    }

    private sealed class MirrorFrameEvents( WaylandOverlayRuntime owner, HostPresenter presenter, OverlayHost host, WlCallback callback, long token,
        bool hiding ) : WlCallback.IEvents
    {
        public void OnDone( uint callbackData )
        {
            host.Surface.Frames.Release( callback );
            if ( hiding && owner._capture.Suppressed )
            {
                host.Take( HostFrameEvent.TransparentDrawn );
                owner._capture.MonitorShown( );
            }

            presenter.Complete( host, token );
        }
    }
}
