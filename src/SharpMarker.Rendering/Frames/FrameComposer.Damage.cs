using System.Collections.Immutable;
using System.Diagnostics;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering;

public sealed partial class FrameComposer
{
    private void ExpandChromeDamage( DamageRegions damage, ImmutableArray<DisplayNode> nodes, Viewport viewport, float scale, Rect2 full )
    {
        for ( var pass = 0; pass < nodes.Length; pass++ )
        {
            var changed = false;
            foreach ( var node in nodes )
            {
                if ( node.Payload is PresentationVisual { Kind: PresentationKind.Spotlight, Magnification: > 1 } magnified )
                {
                    changed |= ExpandMagnifiedOpening( damage, magnified, scale );
                }

                if ( node.Payload is LoupeVisual loupe )
                {
                    changed |= ExpandLoupe( damage, node, loupe, viewport, scale );
                }

                // Chrome that paints the same under any clip is repainted where damage crosses it, not whole.
                if ( node.Key.Layer > NodeLayer.Document && node.Payload is not QuestionMarksVisual &&
                     !DamageFor( node.Payload ).PaintsExactlyUnderClip( node, scale ) )
                {
                    var bounds = DeviceBounds( node, viewport, scale );
                    if ( damage.Overlaps( bounds ) )
                    {
                        changed |= damage.Add( bounds );
                    }
                }
            }

            if ( !changed )
            {
                return;
            }
        }
    }

    /// <summary>Whether the node is a spotlight drawn from its cached mask, whose motion damages only its holes.</summary>
    private static bool IsCachedSpotlight( DisplayNode node, float scale ) =>
        node.Payload is PresentationVisual { Kind: PresentationKind.Spotlight } spotlight && PresentationPainter.CanCacheSpotlight( spotlight, scale );

    private Rect2 DeviceBounds( DisplayNode node, Viewport viewport, float scale )
    {
        var bounds = DamageFor( node.Payload ).PaintedBounds( node );

        // Chrome that dodges a stroke is drawn, and so damaged, where its offset puts it on the output.
        var shown = node.Space == NodeSpace.World ? viewport.ToScreen( bounds ) : bounds;

        return ShapePainter.DeviceRect( node.Offset == default ? shown : shown.Translate( node.Offset ), scale );
    }

    private static Rect2? Union( Rect2? left, Rect2? right ) => left is null ? right : right is null ? left : left.Value.Union( right.Value );

    private int Composite( SKCanvas canvas, ImmutableArray<DisplayNode> nodes, Viewport viewport, float scale, DamageRegions damage,
        Viewport? rasterViewport = null, SKBitmap? target = null, Action<SKCanvas>? exposed = null, (float X, float Y) shift = default )
    {
        var paints = 0;
#if WAYSCRIBER_DIAGNOSTICS
        var compositeStarted = Stopwatch.GetTimestamp( );
        var beforeClamp = damage.Area;
#endif
        if ( target is not null )
        {
            damage.Clamp( new( 0, 0, target.Width, target.Height ) );
        }

        if ( damage.Bounds is { } )
        {
            using var canvasScope = new CanvasScope( canvas );
            using var clip = new DamageClip( damage );
            clip.Apply( canvas );
            var scaled = rasterViewport is not null && rasterViewport.Zoom != viewport.Zoom;
            if ( target is not null && (scaled || damage.BoundsCover( new( 0, 0, target.Width, target.Height ) )) )
            {
                LastCompositeUsedBands = true;
                CompositeDocumentBands( canvas, target, viewport, scale, rasterViewport, shift,
                    damage );
            }
            else
            {
                LastCompositeUsedBands = false;
                CompositeDocument( canvas, viewport, scale, rasterViewport, shift );
            }

            exposed?.Invoke( canvas );
#if WAYSCRIBER_DIAGNOSTICS
            RecordDocumentComposite( viewport, rasterViewport, target, damage, beforeClamp, compositeStarted );
            var chromeStarted = Stopwatch.GetTimestamp( );
#endif

            // A run of nodes below full opacity is painted into one layer, laid down at that opacity once the run ends, so that an
            // island and the controls on it dim together instead of each over the other.
            var remap = _shapes.Colors.Mapping is { IsEmpty: false };
            var profileUiStarted = false;
            var dimmed = 1f;
            for ( var index = 0; index < nodes.Length; index++ )
            {
                var node = nodes[index];
                if ( node.Key.Layer <= NodeLayer.Document || node.Payload is LoupeVisual or QuestionMarksVisual ||
                     !damage.Overlaps( DeviceBounds( node, viewport, scale ) ) )
                {
                    continue;
                }

                if ( remap && !profileUiStarted && node.Key.Layer >= NodeLayer.Chrome )
                {
                    _profile.BeforeChrome( canvas, target, damage, _shapes.Colors );
                    profileUiStarted = true;
                }

                if ( node.Opacity != dimmed )
                {
                    Dim( canvas, dimmed, node.Opacity, RunBounds( nodes, index, viewport, scale, damage ) );
                    dimmed = node.Opacity;
                }

                _text.BeginFrame( );
                using var nodeScope = new CanvasScope( canvas );
                canvas.Scale( scale );
                if ( node.Offset != default )
                {
                    canvas.Translate( node.Offset.X, node.Offset.Y );
                }

                canvas.Scale( node.CoordinateScale );

                if ( node.Space == NodeSpace.World )
                {
                    canvas.Translate( viewport.Origin.X, viewport.Origin.Y );
                    canvas.Scale( viewport.Zoom );
                }

                var fullTarget = target is null ? new Rect2( 0, 0, _raster.Info.Width, _raster.Info.Height ) : new( 0, 0, target.Width, target.Height );
                PaintMagnifier( canvas, node, viewport, scale, rasterViewport, shift );

                if ( PaintLiveNode( canvas, node, fullTarget, viewport, scale ) )
                {
                    paints++;
                }

                canvas.Restore( );
                RecordChromeText( node.Key );
            }

            Dim( canvas, dimmed, 1, default );
            if ( remap )
            {
                if ( !profileUiStarted )
                {
                    _profile.BeforeChrome( canvas, target, damage, _shapes.Colors );
                }

                _profile.AfterChrome( canvas, target, damage, _shapes.Colors );
            }

            // Question badges match the saved colours, including when a display profile remaps the canvas or other chrome.
            paints += _questionBadges.Paint( canvas, damage );
            paints += PaintLoupes( canvas, nodes, viewport, scale, rasterViewport, shift, damage, target );
            canvas.Restore( );
#if WAYSCRIBER_DIAGNOSTICS
            _metrics = _metrics with { ChromePaintMs = Stopwatch.GetElapsedTime( chromeStarted ).TotalMilliseconds };
#endif
        }

        RetireHeldChromeText( );
        canvas.Flush( );

        return paints;
    }

    public void Dispose( )
    {
        _liveRasters.Dispose( );
        _owner.Dispose( );
        _raster.Dispose( );
        foreach ( var target in _targets.Values )
        {
            target.Dispose( );
        }

        _targets.Clear( );
        _questionBadges.Dispose( );
        _profile.Clear( );
        _replace.Dispose( );
        _dim.Dispose( );
        _thumbnails.Dispose( );
        _pageTransitions.Dispose( );
        _shapes.Dispose( );
        _chrome.Dispose( );
        _spotlightMagnifier.Dispose( );
        _pixelLoupe?.Dispose( );
    }
}
