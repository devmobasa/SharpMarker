using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>The pixel loupe of the region picker and the eyedropper, painted over the finished frame.</summary>
public sealed partial class FrameComposer
{
    private PixelLoupe? _pixelLoupe;

    /// <summary>
    /// Paints each loupe the damage reaches over the finished frame: after the other chrome and after any colour profile has mapped the frame,
    /// so that the eyedropper's loupe reads exactly the pixels its click reads, and no later pass maps or spares anything the loupe painted.
    /// Answers how many loupes were painted.
    /// </summary>
    private int PaintLoupes( SKCanvas canvas, ImmutableArray<DisplayNode> nodes, Viewport viewport, float scale, Viewport? rasterViewport,
        (float X, float Y) shift, DamageRegions damage, SKBitmap? target )
    {
        var paints = 0;
        foreach ( var node in nodes )
        {
            if ( node.Payload is not LoupeVisual loupe || !damage.Overlaps( DeviceBounds( node, viewport, scale ) ) )
            {
                continue;
            }

            _text.BeginFrame( );
            using var nodeScope = new CanvasScope( canvas );
            canvas.Scale( scale );
            canvas.ClipRect( RenderPrimitives.Rect( node.Bounds ) );
            PaintLoupe( canvas, node, loupe, viewport, scale, rasterViewport, shift, target );
            canvas.Restore( );
            RecordChromeText( node.Key );
            paints++;
        }

        return paints;
    }

    /// <summary>
    /// The eyedropper's loupe reads the frame as composed, which is what its click reads. The region picker's reads the retained raster, the
    /// canvas under the scrim and selection as its screenshot crops it. Either shows only where the pixel under the pointer is opaque.
    /// </summary>
    private void PaintLoupe( SKCanvas canvas, DisplayNode node, LoupeVisual loupe, Viewport viewport, float scale, Viewport? rasterViewport,
        (float X, float Y) shift, SKBitmap? target )
    {
        _pixelLoupe ??= new( _text );
        _pixelLoupe.Light = _chrome.Light;
        if ( loupe.Source == LoupeSource.Screen )
        {
            if ( target is not null )
            {
                canvas.Flush( );
                _pixelLoupe.PaintScreen( canvas, target, node.Bounds, loupe, scale, _shapes.Colors );
            }

            return;
        }

        if ( _raster.Image is not { } pixels )
        {
            return;
        }

        var transform = SKMatrix.Identity;
        if ( rasterViewport is not null )
        {
            var (ratio, left, top, _) = Composed( viewport, scale, rasterViewport, shift );
            transform = SKMatrix.CreateScaleTranslation( ratio, ratio, left, top );
        }

        _pixelLoupe.PaintCanvas( canvas, pixels, node.Bounds, loupe, scale, transform, _shapes.Colors );
    }

    /// <summary>A changed pixel under a loupe changes its cells and its hex code, though the panel beside the pointer may not overlap it.</summary>
    private bool ExpandLoupe( DamageRegions damage, DisplayNode node, LoupeVisual loupe, Viewport viewport, float scale )
    {
        var reach = LoupeVisual.Pixels / 2 + 1;
        var x = MathF.Floor( loupe.Pointer.X * scale );
        var y = MathF.Floor( loupe.Pointer.Y * scale );
        var sampled = new Rect2( x - reach, y - reach, x + reach, y + reach );
        var bounds = DeviceBounds( node, viewport, scale );

        return damage.Overlaps( sampled ) && damage.Add( bounds );
    }
}
