using System.Collections.Immutable;
using System.Diagnostics;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering;

public sealed partial class FrameComposer
{
    public int RasterAllocations => _raster.Allocations;

    /// <summary>True only when the retained raster represents this exact view rather than a transformed preview.</summary>
    public bool IsSharp( Viewport viewport ) => _raster.IsSharp( viewport );

    public bool IsSharp( Viewport viewport, ImmutableArray<DisplayNode> nodes )
    {
        _owner.Check( );
        var (visual, background) = Contents( nodes );

        return IsSharp( viewport ) &&
               visual.Nodes == _visual.Nodes &&
               visual.Preview == _visual.Preview &&
               visual.Draft == _visual.Draft &&
               background == _background;
    }

    private FrameResult MeasuredTransform( SKBitmap target, ImmutableArray<DisplayNode> nodes, Viewport viewport, float scale, long started )
    {
        var result = TransformView( target, nodes, viewport, scale );
        _viewPolicy.Transform( Stopwatch.GetElapsedTime( started )
            .TotalMilliseconds );
#if WAYSCRIBER_DIAGNOSTICS
        return CompleteMetrics( result, started );
#else
        return result;
#endif
    }

    private bool UseCachedView( SKBitmap target, DocumentVisual visual, Backdrop background, Viewport viewport, float scale, bool transient, bool forceFull,
        bool adaptive ) => transient &&
                           !adaptive &&
                           !forceFull &&
                           CanTransformView( target, visual, background, viewport, scale ) &&
                           (_raster.View != viewport || _raster.Transformed);

    private bool CanTransformView( SKBitmap target, DocumentVisual visual, Backdrop background, Viewport viewport, float scale ) =>
        _raster.CanTransform( target.Info, viewport, scale ) &&
        _background == background &&
        _visual.Nodes == visual.Nodes &&
        _visual.Preview == visual.Preview &&
        _visual.Draft == visual.Draft;

    private (DamageRegions Regions, bool Invalidated, bool NodesChanged, bool Placed, int PressurePrefix) PrepareDocumentDamage( SKBitmap target,
        DocumentVisual visual, Backdrop background, Viewport viewport, float scale, bool forceFull, Rect2 full )
    {
        var invalidated = _raster.Invalidates( target.Info, viewport, scale ) || _background != background;
        var nodesChanged = visual.Nodes != _visual.Nodes;
        var documentChanged = nodesChanged || visual.Preview != _visual.Preview || visual.Draft != _visual.Draft;
        CollectPreviewTargets( _visual.Preview, visual.Preview );
        var regions = new DamageRegions( );
        var pressurePrefix = 0;
        var reusedPan = invalidated && !forceFull && !_raster.Transformed && ReuseWholePixelPan( target, visual, background, viewport, scale, regions );

        // Painting all of it places the board afresh from the view: nothing kept needs the carried origin then, and held pans that rebuilt the
        // view a little off at each step must not leave paper where they carried it.
        var placed = invalidated && !reusedPan || forceFull || _raster.Transformed;
        if ( placed )
        {
            regions.Add( full );
            _raster.BoardOrigin = Placement( viewport, scale );
        }
        else if ( documentChanged )
        {
            DocumentDamage( _visual, visual, viewport, scale, regions );
            pressurePrefix = ExpandDocumentDamage( regions, visual, viewport, scale, full, settled: true );
        }

        return (regions, invalidated, nodesChanged, placed, pressurePrefix);
    }

    private FrameResult TransformView( SKBitmap target, ImmutableArray<DisplayNode> nodes, Viewport viewport, float scale )
    {
        var full = new Rect2( 0, 0, target.Width, target.Height );
        var damage = new DamageRegions( );
        damage.Add( full );
        ChromeDamage( nodes, viewport, scale, damage );
#if WAYSCRIBER_DIAGNOSTICS
        var beforeClamp = damage.Area;
#endif
        damage.Clamp( full );
#if WAYSCRIBER_DIAGNOSTICS
        _metrics = _metrics with { Clamped = beforeClamp != damage.Area };
#endif
        foreach ( var state in _targets.Values )
        {
            state.Pending.Add( full );
        }

        if ( !_targets.TryGetValue( target, out var targetState ) )
        {
            targetState = new( target );
            _targets.Add( target, targetState );
        }

        var exposure = new DamageRegions( );
        var repainted = false;
        var resampled = _viewport is { } previous &&
                        previous.Zoom == viewport.Zoom &&
                        previous.Origin != viewport.Origin &&
                        _raster.View!.Zoom != viewport.Zoom;

        if ( resampled )
        {
            RebaseCachedZoom( target, _viewport!, scale );
        }

        var magnified = HasMagnifiedSpotlight( nodes, viewport );
        if ( magnified && _raster.View!.Zoom > viewport.Zoom )
        {
            RebaseCachedZoom( target, viewport, scale );
        }

        var preview = viewport;
        var shift = (X: 0f, Y: 0f);
        if ( _raster.View!.Zoom == viewport.Zoom )
        {
            var before = _raster.View;
            var dx = MathF.Round( (viewport.Origin.X - before.Origin.X) * scale, MidpointRounding.AwayFromZero );
            var dy = MathF.Round( (viewport.Origin.Y - before.Origin.Y) * scale, MidpointRounding.AwayFromZero );
            preview = viewport with
            {
                // The pan snaps to whole device pixels; a moved board keeps its offset, so the origin is what snaps.
                Pan = PanAt( new( before.Origin.X + dx / scale, before.Origin.Y + dy / scale ), viewport )
            };

            shift = (dx, dy);
            ExposedStrips( dx, dy, target.Width, target.Height, exposure );
            repainted = exposure.Area == target.Width * ( double ) target.Height;
            if ( dx != 0 || dy != 0 )
            {
                _raster.MarkTransformed( );
            }
        }

        void PaintExposure( SKCanvas canvas )
        {
            if ( exposure.Bounds is null )
            {
                return;
            }

            using var scope = new CanvasScope( canvas );
            using var clip = new DamageClip( exposure );
            clip.Apply( canvas );
            canvas.Clear( SKColors.Transparent );

            // The board moved with the kept pixels by the snapped whole pixels, so its paper joins theirs.
            PaintBackground( canvas, _background, preview, scale, (_raster.BoardOrigin.X + shift.X, _raster.BoardOrigin.Y + shift.Y) );
            _shapes.PaintOver( _background, preview );
            _shapes.PaintDamagedDocument( canvas, _visual, preview, scale, target.Info, clip );
        }

        var rebased = ShouldRebaseSpotlightView( exposure, target, repainted, magnified );
        if ( rebased )
        {
            var spare = _raster.BeginRebase( target.Info );
            using var pixels = spare.PeekPixels( );
            using var bitmap = new SKBitmap( );
            if ( !bitmap.InstallPixels( pixels ) )
            {
                throw new InvalidOperationException( "Unable to wrap the retained pan raster." );
            }

            CompositeDocumentBands( spare.Canvas, bitmap, preview, scale, _raster.View, shift );
            PaintExposure( spare.Canvas );
            spare.Canvas.Flush( );
            _raster.Promote( preview );
            _raster.BoardOrigin = (_raster.BoardOrigin.X + shift.X, _raster.BoardOrigin.Y + shift.Y);
        }

        var paints = Composite( targetState.Canvas, nodes, preview, scale, damage, _raster.View,
            target, rebased ? null : PaintExposure, rebased ? default : shift );

        targetState.Pending.Clear( );
        RetainCaches( nodes, _visual, _background, viewport, nodesChanged: false );
        _shapes.EndFrame( nodes.Any( node => node.Payload is InkVisual ) );
        _previous = nodes;
        _viewport = viewport;

        return new( full, repainted, paints )
        {
            Regions = [full],
            DocumentRegions = repainted ? [full] : [],
            ExposureRegions = exposure.ToImmutable( ),
            CachedViewResampled = resampled
        };
    }

    /// <summary>The pan that puts the scene origin at <paramref name="origin"/> on this surface, with the viewport's zoom and offsets.</summary>
    private static Vector2 PanAt( Vector2 origin, Viewport viewport ) => new( origin.X + viewport.TopLeft.X * viewport.Zoom,
        origin.Y + viewport.TopLeft.Y * viewport.Zoom );

    private void RebaseCachedZoom( SKBitmap target, Viewport viewport, float scale )
    {
        // Switching from an unsettled zoom to a pan keeps a transformed cache, rather than
        // painting the document. Subsequent pan frames can shift it and refresh exposed strips.
        var spare = _raster.BeginRebase( target.Info );
        using var pixels = spare.PeekPixels( );
        using var bitmap = new SKBitmap( );
        if ( !bitmap.InstallPixels( pixels ) )
        {
            throw new InvalidOperationException( "Unable to wrap the retained zoom raster." );
        }

        CompositeDocumentBands( spare.Canvas, bitmap, viewport, scale, _raster.View, default );
        _raster.Promote( viewport );
        _raster.BoardOrigin = Placement( viewport, scale );
        _raster.MarkTransformed( );
    }

    /// <summary>
    /// Where the kept pixels go on a frame of this view: scaled by the ratio of the zooms and moved by the origins' difference, or at the same
    /// zoom by <paramref name="shift"/>, the whole device pixels the pan was snapped to, and where the board's origin then lies, which paper is
    /// placed from; none where a zoom resamples them.
    /// </summary>
    private (float Ratio, float Left, float Top, (double X, double Y)? Board) Composed( Viewport viewport, float scale, Viewport? rasterViewport,
        (float X, float Y) shift )
    {
        if ( rasterViewport is null )
        {
            return (1, 0, 0, _raster.BoardOrigin);
        }

        var ratio = viewport.Zoom / rasterViewport.Zoom;
        if ( ratio == 1 )
        {
            return (1, shift.X, shift.Y, (_raster.BoardOrigin.X + shift.X, _raster.BoardOrigin.Y + shift.Y));
        }

        return (ratio, scale * (viewport.Origin.X - ratio * rasterViewport.Origin.X), scale * (viewport.Origin.Y - ratio * rasterViewport.Origin.Y), null);
    }

    private void CompositeDocument( SKCanvas canvas, Viewport viewport, float scale, Viewport? rasterViewport, (float X, float Y) shift )
    {
        var (ratio, left, top, board) = Composed( viewport, scale, rasterViewport, shift );
        if ( ratio == 1 && left == 0 && top == 0 )
        {
            canvas.DrawImage( _raster.Image, 0, 0, new SKSamplingOptions( ), _replace );

            return;
        }

        PaintUncovered( canvas, viewport, scale, ratio, left, top, board );

        using var transform = new CanvasScope( canvas );
        canvas.Translate( left, top );
        canvas.Scale( ratio );
        canvas.DrawImage( _raster.Image, 0, 0, new SKSamplingOptions( SKFilterMode.Nearest, SKMipmapMode.None ), _replace );
        canvas.Restore( );
    }

    private void CompositeDocumentBands( SKCanvas canvas, SKBitmap target, Viewport viewport, float scale, Viewport? rasterViewport, (float X, float Y) shift,
        DamageRegions? damage = null )
    {
        var (ratio, left, top, board) = Composed( viewport, scale, rasterViewport, shift );
        PaintUncovered( canvas, viewport, scale, ratio, left, top, board );

        canvas.Flush( );
        RasterBands.Draw( _raster.Image!, target, left, top, ratio, SKFilterMode.Nearest,
            damage?.Rectangles );
    }

    /// <summary>Where the kept pixels fall short: the background, and after a zoom out the document over it, whose redactions hide the desktop.</summary>
    private void PaintUncovered( SKCanvas canvas, Viewport viewport, float scale, float ratio, float left, float top, (double X, double Y)? board )
    {
        using var scope = new CanvasScope( canvas );
        canvas.ClipRect( SKRect.Create( left, top, _raster.Info.Width * ratio, _raster.Info.Height * ratio ), SKClipOperation.Difference );
        if ( canvas.IsClipEmpty )
        {
            return;
        }

        canvas.Clear( SKColors.Transparent );
        PaintBackground( canvas, _background, viewport, scale, board );

        // A pan leaves its exposed strips here, and its exposure paints them again with the document; only a zoom out leaves them to this paint.
        if ( ratio == 1 )
        {
            return;
        }

        _shapes.PaintOver( _background, viewport );
        _shapes.PaintDocument( canvas, _visual, viewport, new( 0, 0, viewport.Size.Width, viewport.Size.Height ), scale );
    }

    private static void ExposedStrips( float dx, float dy, int width, int height, DamageRegions exposed )
    {
        if ( MathF.Abs( dx ) >= width || MathF.Abs( dy ) >= height )
        {
            exposed.Add( new Rect2( 0, 0, width, height ) );

            return;
        }

        if ( dx != 0 )
        {
            exposed.Add( new Rect2( dx > 0 ? 0 : width + dx, 0, dx > 0 ? dx : width, height ) );
        }

        if ( dy != 0 )
        {
            exposed.Add( new Rect2( MathF.Max( 0, dx ), dy > 0 ? 0 : height + dy, MathF.Min( width, width + dx ), dy > 0 ? dy : height ) );
        }
    }

    /// <summary>
    /// Where the board's origin lies on a canvas painting this view, in device pixels: the scale times the view's origin, worked out in single
    /// precision as the canvas does.
    /// </summary>
    private static (double X, double Y) Placement( Viewport viewport, float scale ) =>
        (( float ) (scale * viewport.Origin.X), ( float ) (scale * viewport.Origin.Y));

    private bool ReuseWholePixelPan( SKBitmap target, DocumentVisual visual, Backdrop background, Viewport viewport, float scale, DamageRegions exposed,
        bool expandEdges = true )
    {
        var rasterView = _raster.View;
        if ( !CanTransformView( target, visual, background, viewport, scale ) ||
             rasterView!.Zoom != viewport.Zoom ||
             expandEdges && visual.Nodes.Any( node => ShapePainter.DependsOnBelow( ( Shape ) node.Payload ) ) )
        {
            return false;
        }

        var dx = (viewport.Origin.X - rasterView.Origin.X) * scale;
        var dy = (viewport.Origin.Y - rasterView.Origin.Y) * scale;
        if ( dx != MathF.Round( dx ) || dy != MathF.Round( dy ) || dx == 0 && dy == 0 || MathF.Abs( dx ) >= target.Width || MathF.Abs( dy ) >= target.Height )
        {
            return false;
        }

        _raster.Shift( target.Info, dx, dy );
        _raster.BoardOrigin = (_raster.BoardOrigin.X + dx, _raster.BoardOrigin.Y + dy);
        if ( dx != 0 )
        {
            exposed.Add( new Rect2( dx > 0 ? 0 : target.Width + dx, 0, dx > 0 ? dx : target.Width, target.Height ) );
        }

        if ( dy != 0 )
        {
            exposed.Add( new Rect2( MathF.Max( 0, dx ), dy > 0 ? 0 : target.Height + dy, MathF.Min( target.Width, target.Width + dx ),
                dy > 0 ? dy : target.Height ) );
        }

        var full = new Rect2( 0, 0, target.Width, target.Height );
        if ( !expandEdges )
        {
            return true;
        }

        foreach ( var node in visual.Nodes )
        {
            var shape = ( Shape ) node.Payload;
            var before = ShapeBounds( shape, visual.Preview, rasterView, scale );
            var after = ShapeBounds( shape, visual.Preview, viewport, scale );
            if ( TouchesEdge( before, full ) || TouchesEdge( after, full ) )
            {
                exposed.Add( after );
            }
        }

        ExpandDocumentDamage( exposed, visual, viewport, scale, full );

        return true;
    }

    private static bool TouchesEdge( Rect2? bounds, Rect2 full ) => bounds is { } box &&
                                                                    box.Intersect( full ) is not null &&
                                                                    (box.Left <= full.Left ||
                                                                     box.Top <= full.Top ||
                                                                     box.Right >= full.Right ||
                                                                     box.Bottom >= full.Bottom);
}
