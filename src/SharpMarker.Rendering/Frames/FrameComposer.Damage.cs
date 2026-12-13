using System.Buffers;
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
    /// <summary>The shapes the previous frame's preview or this one's changes, when the preview changed.</summary>
    private readonly HashSet<ShapeId> _previewTargetIds = [];

    /// <summary>The shapes a changed preview lays text out for.</summary>
    private readonly HashSet<ShapeId> _previewTextIds = [];

    private int ExpandDocumentDamage( DamageRegions damage, DocumentVisual visual, Viewport viewport, float scale, Rect2 full, bool settled = false )
    {
        if ( damage.Rectangles.Count == 0 )
        {
            return 0;
        }

        var firstChanged = FirstChangedDocumentIndex( visual );
        var capacity = visual.Nodes.Length + 1;
        Rect2[]? rented = null;
        Span<Rect2> candidates = capacity <= 128 ? stackalloc Rect2[capacity] : (rented = ArrayPool<Rect2>.Shared.Rent( capacity ));
        try
        {
            var count = 0;
            for ( var index = 0; index < visual.Nodes.Length; index++ )
            {
                var shape = ( Shape ) visual.Nodes[index].Payload;
                if ( (index >= firstChanged || !_shapes.CanClipUnchanged( shape, visual.Preview, settled )) &&
                     ShapeBounds( shape, visual.Preview, viewport, scale ) is { } bounds )
                {
                    candidates[count++] = bounds;
                }
            }

            if ( visual.Draft is { } draft && ShapeBounds( draft, null, viewport, scale ) is { } draftBounds )
            {
                candidates[count++] = draftBounds;
            }

            damage.ExpandThrough( candidates[..count], full );
        }
        finally
        {
            if ( rented is not null )
            {
                ArrayPool<Rect2>.Shared.Return( rented );
            }
        }

        return settled ? firstChanged : 0;
    }

    private int FirstChangedDocumentIndex( DocumentVisual visual )
    {
        for ( var index = 0; index < visual.Nodes.Length; index++ )
        {
            var shape = ( Shape ) visual.Nodes[index].Payload;
            if ( index >= _visual.Nodes.Length ||
                 !Equals( shape, _visual.Nodes[index].Payload ) ||
                 _previewTargetIds.Contains( shape.Id ) )
            {
                return index;
            }
        }

        return visual.Nodes.Length;
    }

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

    private void DocumentDamage( DocumentVisual before, DocumentVisual after, Viewport viewport, float scale, DamageRegions damage )
    {
        if ( before.Draft != after.Draft )
        {
            if ( before.Draft is { } oldDraft )
            {
                damage.Add( ShapeBounds( oldDraft, null, viewport, scale ) );
            }

            if ( after.Draft is { } newDraft )
            {
                damage.Add( ShapeBounds( newDraft, null, viewport, scale ) );
            }
        }

        if ( before.Nodes == after.Nodes )
        {
            _previewDamageIds.Clear( );
            var ids = CollectChangedInk( before.Preview, after.Preview ) ? _previewDamageIds : _previewTargetIds;

            // Visit each preview separately so the painter updates its retained erased set only once per snapshot.
            foreach ( var preview in new[] { before.Preview, after.Preview } )
            {
                foreach ( var id in ids )
                {
                    if ( _shapeLookup.TryGetValue( id, out var target ) )
                    {
                        damage.Add( ShapeBounds( ( Shape ) target.Payload, preview, viewport, scale ) );
                    }
                }
            }

            return;
        }

        _oldShapes.Clear( );
        foreach ( var node in before.Nodes )
        {
            _oldShapes.Add( node.Key, node );
        }

        for ( var index = 0; index < after.Nodes.Length; index++ )
        {
            var node = after.Nodes[index];
            _oldShapes.Remove( node.Key, out var old );
            var shape = ( Shape ) node.Payload;
            var reordered = index >= before.Nodes.Length || before.Nodes[index].Key != node.Key;
            if ( old?.Payload != node.Payload || reordered || _previewTargetIds.Contains( shape.Id ) )
            {
                damage.Add( ShapeBounds( shape, after.Preview, viewport, scale ) );
                if ( old is not null )
                {
                    damage.Add( ShapeBounds( ( Shape ) old.Payload, before.Preview, viewport, scale ) );
                }
            }
        }

        foreach ( var node in _oldShapes.Values )
        {
            damage.Add( ShapeBounds( ( Shape ) node.Payload, before.Preview, viewport, scale ) );
        }
    }

    /// <summary>Between two pixel-erase frames only strokes whose pieces changed are damaged, not every stroke touched so far.</summary>
    private bool CollectChangedInk( ShapePreviewVisual? before, ShapePreviewVisual? after )
    {
        if ( before is not (null or StrokeEraseVisual) || after is not (null or StrokeEraseVisual) || before is null && after is null )
        {
            return false;
        }

        var old = (before as StrokeEraseVisual ?? StrokeEraseVisual.Empty).Pieces;
        var next = (after as StrokeEraseVisual ?? StrokeEraseVisual.Empty).Pieces;
        foreach ( var (id, pieces) in next )
        {
            if ( !old.TryGetValue( id, out var previous ) || previous != pieces )
            {
                _previewDamageIds.Add( id );
            }
        }

        foreach ( var (id, _) in old )
        {
            if ( !next.ContainsKey( id ) )
            {
                _previewDamageIds.Add( id );
            }
        }

        return true;
    }

    /// <summary>
    /// The shapes either preview changes when the preview changes, gathered once a frame, one preview after the other, so each shape's
    /// question is one lookup and the painter's retained erased set moves forward once.
    /// </summary>
    private void CollectPreviewTargets( ShapePreviewVisual? before, ShapePreviewVisual? after )
    {
        _previewTargetIds.Clear( );
        if ( before == after )
        {
            return;
        }

        _shapes.AddPreviewTargets( before, _previewTargetIds );
        _shapes.AddPreviewTargets( after, _previewTargetIds );
    }

    private Rect2? ShapeBounds( Shape shape, ShapePreviewVisual? preview, Viewport viewport, float scale ) =>
        _shapes.PreviewBounds( shape, preview ) is { } bounds ? RoundOut( ScaleRect( viewport.ToScreen( bounds ), scale ) ) : null;

    private Rect2 DeviceBounds( DisplayNode node, Viewport viewport, float scale )
    {
        var bounds = DamageFor( node.Payload ).PaintedBounds( node );

        // Chrome that dodges a stroke is drawn, and so damaged, where its offset puts it on the output.
        var shown = node.Space == NodeSpace.World ? viewport.ToScreen( bounds ) : bounds;

        return RoundOut( ScaleRect( node.Offset == default ? shown : shown.Translate( node.Offset ), scale ) );
    }

    /// <summary>
    /// The board, a picture, or a frozen desktop behind the document, at this view; paper is placed from <paramref name="origin"/> where the
    /// pixels painted into are kept and moved, and from the view otherwise.
    /// </summary>
    private void PaintBackground( SKCanvas canvas, Backdrop background, Viewport viewport, float scale, (double X, double Y)? origin = null )
    {
        using var canvasScope = new CanvasScope( canvas );
        canvas.Scale( scale );
        canvas.Translate( viewport.Origin.X, viewport.Origin.Y );
        canvas.Scale( viewport.Zoom );
        if ( background.Board is not null )
        {
            BoardPainter.Paint( canvas, background, origin: origin, tiles: _shapes.Paper );
        }

        var image = background.Picture;
        var asset = image?.Asset ?? (background.IsLive ? viewport.Frozen?.Asset : null);
        if ( asset is { } id )
        {
            if ( _shapes.BackgroundImage( id ) is null && _images.IsPending( id ) )
            {
                canvas.Clear( background.Color is { } color ? RenderPrimitives.Color( color ) : SKColors.Transparent );

                return;
            }

            PaintUnderlay( canvas, background, origin, _shapes.Paper );
            var destination = BackgroundDestination( image, viewport );
            _shapes.PaintBackgroundImage( canvas, id, destination );
        }

        canvas.Restore( );
    }

    /// <summary>
    /// What is painted under a background image: a picture's underlay, with the board's paper when it takes the board's colour, nothing when
    /// it has none, or black under a frozen desktop.
    /// </summary>
    /// <param name="tiles">The paper tiles to repeat, on the owner thread; none for banded painting on workers.</param>
    private static void PaintUnderlay( SKCanvas canvas, Backdrop background, (double X, double Y)? origin = null, PaperTiles? tiles = null )
    {
        // The clip is the visible source even after panning, zooming or fitting content away from the scene's origin.
        if ( background.Picture is null )
        {
            using var black = new SKPaint { Color = SKColors.Black };
            canvas.DrawPaint( black );

            return;
        }

        BoardPainter.Paint( canvas, background, origin: origin, tiles: tiles );
    }

    /// <summary>
    /// Where a background image stands in the scene: a picture in its stored frame, and a frozen desktop over its own monitor's part of the
    /// canvas, so that it stays under the drawing on any monitor and at any zoom.
    /// </summary>
    private static SKRect BackgroundDestination( ImageBackground? image, Viewport viewport )
    {
        if ( image is null )
        {
            return RenderPrimitives.Rect( viewport.DesktopArea );
        }

        if ( image.Frame is not { } frame )
        {
            throw new ArgumentException( "Image backgrounds require a stored document frame.", nameof( image ) );
        }

        return RenderPrimitives.Rect( frame );
    }

    private static Rect2 ScaleRect( Rect2 box, float scale ) => new( box.Left * scale, box.Top * scale, box.Right * scale, box.Bottom * scale );

    private static Rect2 RoundOut( Rect2 box ) => new( MathF.Floor( box.Left ), MathF.Floor( box.Top ), MathF.Ceiling( box.Right ),
        MathF.Ceiling( box.Bottom ) );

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
