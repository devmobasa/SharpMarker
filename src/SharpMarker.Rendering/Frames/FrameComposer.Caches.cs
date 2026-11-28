using System.Collections.Immutable;
using System.Diagnostics;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering;

public sealed partial class FrameComposer
{
    public static FrameComposer ForController( InteractionController controller, Func<AssetId, ReadOnlyMemory<byte>?> assets,
        Action<ShapeId, Exception>? onShapeFailure = null, Action<ShapeId, Exception>? onPreviewFailure = null,
        Func<AssetId, RasterPixels?>? decodedAssets = null, Func<AssetId, bool>? backgroundPending = null, Action<AssetId>? pixelsConsumed = null,
        CancellationToken stop = default, RenderBudgets? budgets = null, Func<SceneId, Rect2?>? thumbnailFrame = null )
    {
        var text = controller.TextLayout as SkiaTextLayoutEngine ??
                   throw new ArgumentException( "The composed runtime requires the controller's Skia text engine.", nameof( controller ) );

        var images = new ImageSource( assets, decodedAssets, backgroundPending, pixelsConsumed );

        return new( text, images, budgets, onShapeFailure, onPreviewFailure, ( ) => controller.Antialiasing, stop, ( ) => controller.Colors,
            ( ) => controller.LightChrome, ( ) => controller.ChromeAccent, thumbnailFrame );
    }

    /// <summary>Platform must release each retired buffer before disposing or recreating its pixels. The bitmap remains caller-owned.</summary>
    public bool ReleaseTarget( SKBitmap target )
    {
        _owner.Check( );
        if ( !_targets.Remove( target, out var state ) )
        {
            return false;
        }

        state.Dispose( );

        return true;
    }

    /// <summary>Whether this composer already holds an image decoded, so new pixels for it would change nothing it paints.</summary>
    public bool HoldsImage( AssetId asset ) => _shapes.Decoded( asset ) is not null;

    public void InvalidateImages( AssetId? asset = null )
    {
        _owner.Check( );
        _shapes.InvalidateImages( asset );
        _thumbnails.InvalidateImages( asset );

        // A halo decided over the old pixels is in the live rasters too: they are painted again over the new ones.
        if ( LooksBeneath( _shapes.Colors ) )
        {
            _liveRasters.Dispose( );
        }

        _imagesInvalidated = true;
    }

    /// <summary>Whether the view decides halos from what lies beneath: halos under ink, or text halos that contrast with the background.</summary>
    private static bool LooksBeneath( InkColors colors ) => colors.Rimmed || colors.TextHaloOverBackground;

    private void RetireLiveRasterForDisplay( Viewport viewport, float scale )
    {
        if ( _viewport is { } previous && (previous.Size != viewport.Size || _raster.Scale != scale) )
        {
            _liveRasters.Dispose( );
        }
    }

    private void PaintDocumentRegions( DocumentVisual visual, Backdrop background, Viewport viewport, float scale, DamageRegions regions,
        bool clippedPreview = false )
    {
        // Release the sharing snapshot BEFORE mutation.
        var surface = _raster.BeginPaint( );
        _text.BeginFrame( );
        var canvas = surface.Canvas;
        using var canvasScope = new CanvasScope( canvas );
        regions.Clip( canvas );
        canvas.Clear( SKColors.Transparent );
        if ( _raster.Backdrop is { } backdrop )
        {
            canvas.DrawImage( backdrop, 0, 0, new SKSamplingOptions( ), _replace );
        }
        else
        {
            PaintBackground( canvas, background, viewport, scale, _raster.BoardOrigin );
        }

        if ( clippedPreview )
        {
            _shapes.PaintOver( background, viewport );
            _shapes.PaintDamagedDocument( canvas, visual, viewport, scale, _raster.Info, regions );
            canvas.Restore( );
        }
        else
        {
            canvas.Restore( );
            _shapes.PaintOver( background, viewport );
            _shapes.PaintDamagedDocument( canvas, visual, viewport, scale, _raster.Info, regions );
        }

        _raster.EndPaint( );
    }

    private static bool SameChromeText( object? before, object after ) => before is WidgetVisual left &&
                                                                          after is WidgetVisual right &&
                                                                          left.Kind == right.Kind &&
                                                                          left.Label == right.Label &&
                                                                          left.Value == right.Value &&
                                                                          left.Slider == right.Slider &&
                                                                          left.HelpStyle?.FontScale == right.HelpStyle?.FontScale &&
                                                                          left.HelpStyle?.FontFamily == right.HelpStyle?.FontFamily;

    private void RemoveChromeText( NodeKey key )
    {
        if ( _chromeText.Remove( key, out var keys ) )
        {
            UpdateTextOwners( keys, null );
        }
    }

    /// <summary>
    /// Holds the text of a node whose payload changed until the node is painted again, so the labels it shows again are reused, not shaped
    /// again, and <see cref="RecordChromeText"/> retires only those it no longer shows.
    /// </summary>
    private void HoldChromeText( NodeKey key )
    {
        if ( _chromeText.Remove( key, out var keys ) )
        {
            _heldChromeText[key] = keys;
        }
    }

    /// <summary>Records the text a chrome node has just painted: the set it held when it painted the same labels, or else the new set.</summary>
    private void RecordChromeText( NodeKey key )
    {
        if ( _chromeText.ContainsKey( key ) )
        {
            return;
        }

        _heldChromeText.Remove( key, out var held );
        if ( held is not null && _text.HasLaidOutExactly( held ) )
        {
            _chromeText[key] = held;

            return;
        }

        var keys = _text.DocumentKeys( );
        _chromeText[key] = keys;
        UpdateTextOwners( held, keys );
    }

    /// <summary>Retires the held text of changed nodes the frame did not paint again, as their next paint lays its text out afresh.</summary>
    private void RetireHeldChromeText( )
    {
        foreach ( var keys in _heldChromeText.Values )
        {
            UpdateTextOwners( keys, null );
        }

        _heldChromeText.Clear( );
    }

    private void UpdateTextOwners( IReadOnlySet<SkiaTextLayoutEngine.TextKey>? before, IReadOnlySet<SkiaTextLayoutEngine.TextKey>? after )
    {
        if ( before is not null )
        {
            foreach ( var key in before )
            {
                if ( after?.Contains( key ) == true )
                {
                    continue;
                }

                var count = _textOwners[key] - 1;
                if ( count == 0 )
                {
                    _textOwners.Remove( key );
                    _text.Retire( key );
                }
                else
                {
                    _textOwners[key] = count;
                }
            }
        }

        if ( after is not null )
        {
            foreach ( var key in after )
            {
                if ( before?.Contains( key ) != true )
                {
                    _textOwners[key] = _textOwners.GetValueOrDefault( key ) + 1;
                }
            }
        }
    }

    private void UpdateBackgroundRaster( SKImageInfo info, Backdrop background, Viewport viewport, float scale, bool invalidated )
    {
        if ( invalidated )
        {
            _raster.ReplaceBackdrop( null );
            if ( background.Picture is not null || background.IsLive && viewport.Frozen is not null )
            {
                var image = background.Picture;
                var id = image?.Asset ?? viewport.Frozen!.Asset;
                var decoded = _shapes.BackgroundImage( id );
                using var backdrop = new SKBitmap( info );
                if ( decoded is null )
                {
                    using var canvas = new SKCanvas( backdrop );
                    canvas.Clear( SKColors.Transparent );
                    PaintBackground( canvas, background, viewport, scale, _raster.BoardOrigin );
                }
                else
                {
                    var destination = BackgroundDestination( image, viewport );
                    RasterBands.Paint( backdrop, canvas =>
                    {
                        canvas.Clear( SKColors.Transparent );
                        canvas.Scale( scale );
                        canvas.Translate( viewport.Origin.X, viewport.Origin.Y );
                        canvas.Scale( viewport.Zoom );
                        PaintUnderlay( canvas, background, _raster.BoardOrigin );
                        using var paint = new SKPaint { Color = SKColors.White };
                        ShapePainter.PaintDecodedImage( canvas, decoded, SKRect.Create( decoded.Width, decoded.Height ), destination, paint );
                    } );
                }

                backdrop.SetImmutable( );
                _raster.ReplaceBackdrop( SKImage.FromBitmap( backdrop ) );
            }
        }
    }

    private void RetainCaches( ImmutableArray<DisplayNode> nodes, DocumentVisual visual, Backdrop background, Viewport viewport, bool nodesChanged )
    {
        if ( nodesChanged )
        {
            _shapes.CollectTextReferences( new( visual.Nodes, null ), _nextDocumentText );
            UpdateTextOwners( _documentText, _nextDocumentText );
            (_documentText, _nextDocumentText) = (_nextDocumentText, _documentText);
            _shapeLookup.Clear( );
            foreach ( var node in visual.Nodes )
            {
                _shapeLookup.Add( (( Shape ) node.Payload).Id, node );
            }
        }

        // Preview text keys are small; unchanged document references remain retained without scanning the scene each chrome frame.
        if ( visual.Preview != _visual.Preview )
        {
            var previewNodes = ImmutableArray.CreateBuilder<DisplayNode>( );
            _previewTextIds.Clear( );
            if ( CanChangeText( visual.Preview ) )
            {
                _shapes.AddPreviewTargets( visual.Preview, _previewTextIds );
            }

            foreach ( var id in _previewTextIds )
            {
                if ( _shapeLookup.TryGetValue( id, out var node ) )
                {
                    previewNodes.Add( node );
                }
            }

            var previewText = _shapes.TextReferences( new( previewNodes.ToImmutable( ), visual.Preview ) );
            UpdateTextOwners( _previewText, previewText );
            _previewText = previewText;
        }

        Shape? live = null;
        foreach ( var node in nodes )
        {
            if ( node.Payload is Shape shape )
            {
                live = shape;

                break;
            }
        }

        if ( nodesChanged || _liveId != live?.Id || _background != background || _viewport?.Frozen?.Asset != viewport.Frozen?.Asset )
        {
            _liveId = live?.Id;
            _shapes.Retain( visual.Nodes, live is null ? [] : [live], background.Picture?.Asset ?? (background.IsLive ? viewport.Frozen?.Asset : null) );
        }

        // With no preview showing, the last one's damage has been painted: its resolved targets would only keep their geometry alive, as
        // after a cancel, which leaves the document's nodes as they were.
        if ( visual.Preview is null )
        {
            _shapes.ForgetResolvedPreviews( );
        }
    }

    /// <summary>
    /// Whether the preview can change how its targets' text is laid out: one that resizes, restyles or replaces them. Moved, turned and
    /// erased shapes keep their committed text.
    /// </summary>
    private static bool CanChangeText( ShapePreviewVisual? preview ) => preview is ResizeVisual or StyleVisual or RestyleVisual or ReplaceVisual;

    private static void ValidateTarget( SKBitmap target, Viewport viewport, float scale )
    {
        if ( target.GetPixels( ) == 0 ||
             !float.IsFinite( scale ) ||
             scale <= 0 ||
             !HasTargetPixelSize( target, viewport, scale ) ||
             target.ColorType is not (SKColorType.Rgba8888 or SKColorType.Bgra8888) ||
             target.AlphaType != SKAlphaType.Premul )
        {
            throw new ArgumentException( "The target must be premultiplied RGBA or BGRA at the viewport's pixel scale.", nameof( target ) );
        }
    }

    private static bool HasTargetPixelSize( SKBitmap target, Viewport viewport, float scale )
    {
        var size = TargetPixelSize.For( viewport.Size, scale );

        return target.Width == size.Width && target.Height == size.Height;
    }

    private static readonly DocumentVisual EmptyDocument = new( [], null );

    /// <summary>The document and its background as shown: a colour profile may show a board as paper.</summary>
    private (DocumentVisual Visual, Backdrop Background) Contents( ImmutableArray<DisplayNode> nodes )
    {
        var visual = EmptyDocument;
        var background = Backdrop.Live;
        foreach ( var node in nodes )
        {
            if ( node.Payload is DocumentVisual document )
            {
                visual = document;
            }
            else if ( node.Payload is Backdrop backdrop )
            {
                background = backdrop;
            }
        }

        return (visual, _shapes.Colors.Shown( background ));
    }

    private static bool SpotlightMotionDamage( DisplayNode? old, DisplayNode node, float scale, DamageRegions damage )
    {
        if ( old?.Payload is not PresentationVisual { Kind: PresentationKind.Spotlight } before ||
             node.Payload is not PresentationVisual { Kind: PresentationKind.Spotlight } after ||
             old.Bounds != node.Bounds ||
             old.Space != NodeSpace.Screen ||
             node.Space != NodeSpace.Screen ||
             before.Radius != after.Radius ||
             before.Opacity != after.Opacity ||
             before.Feather != after.Feather ||
             !PresentationPainter.CanCacheSpotlight( after, scale ) )
        {
            return false;
        }

        // The dimmed area is unchanged. Only the old and new antialiased holes need recompositing, where each node draws its hole: another
        // monitor draws the toolbar monitor's spotlight moved by its place.
        var radius = before.Radius + 3 / scale;
        damage.Add( HoleDamage( before.Position + old.Offset, radius, scale ) );
        damage.Add( HoleDamage( after.Position + node.Offset, radius, scale ) );

        return true;
    }

    private static Rect2 HoleDamage( Point2 center, float radius, float scale ) =>
        RoundOut( ScaleRect( new( center.X - radius, center.Y - radius, center.X + radius, center.Y + radius ), scale ) );

    private bool PaintLiveNode( SKCanvas canvas, DisplayNode node, Rect2 fullTarget, Viewport viewport, float scale )
    {
        if ( node.Payload is PageTransitionVisual transition )
        {
            _pageTransitions.Paint( canvas, node.DrawingBounds, transition );

            return true;
        }

        if ( node.Payload is ImageCropVisual crop )
        {
            _shapes.PaintCrop( canvas, crop );
        }
        else if ( node.Payload is RecognizedShapeVisual recognized )
        {
            _liveRasters.Paint( canvas, node, DeviceBounds( node, viewport, scale ), fullTarget, ( raster, _ ) => _shapes.Paint( raster, recognized.Shape ) );
        }
        else if ( node.Payload is InkVisual { StableCoverage: true, HasPressure: false } stableInk )
        {
            _liveRasters.Paint( canvas, node, DeviceBounds( node, viewport, scale ), fullTarget,
                ( raster, region ) => _shapes.PaintInk( raster, stableInk, region ) );
        }
        else if ( node.Payload is Shape shape )
        {
            _shapes.Paint( canvas, shape );
        }
        else if ( node.Payload is InkVisual ink )
        {
            _shapes.PaintInk( canvas, ink );
        }
        else if ( node.Payload is SceneThumbnailVisual thumbnail )
        {
            canvas.ClipRect( RenderPrimitives.Rect( node.DrawingBounds ) );
            _thumbnails.Paint( canvas, RenderPrimitives.Rect( node.DrawingBounds ), thumbnail, scale * node.CoordinateScale );

            return true;
        }
        else
        {
            canvas.ClipRect( RenderPrimitives.Rect( node.DrawingBounds ) );
            _chrome.Paint( canvas, node );

            return true;
        }

        return false;
    }

    /// <summary>
    /// Lays down the layer of a dimmed run that ends, and begins one for the next run when it is dimmed too, only as large as that run,
    /// so a pan that damages the whole output does not need an offscreen layer as large.
    /// </summary>
    private void Dim( SKCanvas canvas, float ending, float next, Rect2 bounds )
    {
        if ( ending < 1 )
        {
            canvas.Restore( );
        }

        if ( next < 1 )
        {
            _dim.Color = SKColors.White.WithAlpha( ( byte ) MathF.Round( Math.Clamp( next, 0, 1 ) * 255 ) );
            canvas.SaveLayer( RenderPrimitives.Rect( bounds ), _dim );
        }
    }

    /// <summary>The device bounds of the dimmed run a node begins: it and the painted nodes after it until one of another opacity.</summary>
    private Rect2 RunBounds( ImmutableArray<DisplayNode> nodes, int start, Viewport viewport, float scale, DamageRegions damage )
    {
        Rect2? bounds = null;
        for ( var index = start; index < nodes.Length; index++ )
        {
            var node = nodes[index];
            var device = DeviceBounds( node, viewport, scale );
            if ( node.Key.Layer <= NodeLayer.Document || !damage.Overlaps( device ) )
            {
                continue;
            }

            if ( node.Opacity != nodes[start].Opacity )
            {
                break;
            }

            bounds = Union( bounds, device );
        }

        return bounds ?? default;
    }
}
