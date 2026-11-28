using System.Collections.Immutable;
using System.Diagnostics;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>Composes frames over the retained document raster. Chrome changes diff only the small surface list, never the scene.</summary>
public sealed partial class FrameComposer : IDisposable
{
    internal bool LastCompositeUsedBands { get; private set; }

    private readonly ViewRenderPolicy _viewPolicy = new( );

    private readonly RenderOwner _owner = new( );

    private readonly ShapePainter _shapes;

    private readonly LiveRasterCache _liveRasters = new( );

    private readonly ChromePainter _chrome;

    private readonly SpotlightMagnifier _spotlightMagnifier = new( );

    private readonly SceneThumbnails _thumbnails;

    private readonly PageTransitionPainter _pageTransitions;

    private readonly SkiaTextLayoutEngine _text;

    private HashSet<SkiaTextLayoutEngine.TextKey> _documentText = [];

    private HashSet<SkiaTextLayoutEngine.TextKey> _nextDocumentText = [];

    private readonly HashSet<ShapeId> _previewDamageIds = [];

    private readonly Dictionary<NodeKey, IReadOnlySet<SkiaTextLayoutEngine.TextKey>> _chromeText = [];

    /// <summary>The text of chrome nodes that changed this frame, held until each is painted again.</summary>
    private readonly Dictionary<NodeKey, IReadOnlySet<SkiaTextLayoutEngine.TextKey>> _heldChromeText = [];

    private readonly Dictionary<ShapeId, DisplayNode> _shapeLookup = [];

    private IReadOnlySet<SkiaTextLayoutEngine.TextKey> _previewText = new HashSet<SkiaTextLayoutEngine.TextKey>( );

    private ShapeId? _liveId;

    private readonly SKPaint _replace = new( ) { BlendMode = SKBlendMode.Src };

    /// <summary>Lays down a run of nodes below full opacity, as the idle toolbar's, at that opacity.</summary>
    private readonly SKPaint _dim = new( );

    private readonly RetainedDocumentRaster _raster = new( );

    private sealed class TargetState( SKBitmap bitmap ) : IDisposable
    {
        internal SKCanvas Canvas { get; } = new( bitmap );

        internal DamageRegions Pending { get; } = new( );

        public void Dispose( ) => Canvas.Dispose( );
    }

    private readonly Dictionary<SKBitmap, TargetState> _targets = [];

    private readonly Dictionary<SkiaTextLayoutEngine.TextKey, int> _textOwners = [];

    private ImmutableArray<DisplayNode> _previous = [];

    private DocumentVisual _visual = new( [], null );

    /// <summary>Where the images come from, for the shape painter and for knowing whether a background is still on its way.</summary>
    private readonly IImageSource _images;

    private readonly NodeDamage _inkDamage;

    private readonly NodeDamage _shapeDamage;

    private Backdrop _background = Backdrop.Live;

    private Viewport? _viewport;

    private readonly Dictionary<NodeKey, DisplayNode> _oldNodes = [];

    private readonly Dictionary<NodeKey, DisplayNode> _oldShapes = [];

    public FrameComposer( SkiaTextLayoutEngine text, IImageSource images, RenderBudgets? budgets = null, Action<ShapeId, Exception>? onShapeFailure = null,
        Action<ShapeId, Exception>? onPreviewFailure = null, Func<bool>? antialiasing = null, CancellationToken stop = default,
        Func<InkColors>? colors = null, Func<bool>? lightChrome = null, Func<Rgba?>? chromeAccent = null, Func<SceneId, Rect2?>? thumbnailFrame = null )
    {
        _colors = colors ?? (( ) => InkColors.AsDrawn);
        _lightChrome = lightChrome ?? (( ) => false);
        _chromeAccent = chromeAccent ?? (( ) => null);
        _images = images;
        _antialiasing = antialiasing ?? (( ) => true);
        _text = text;
        _shapes = new( text, images, budgets, onShapeFailure, onPreviewFailure, stop );
        _chrome = new( text );
        _inkDamage = new InkNode( _shapes );
        _shapeDamage = new ShapeNode( _shapes );
        _thumbnails = new( text, _shapes.Decoded, thumbnailFrame );
        _pageTransitions = new( text, _shapes.Decoded );
    }

    /// <summary>A composer whose image source is made of these callbacks, any of them absent, as <see cref="ImageSource"/> makes it.</summary>
    public FrameComposer( SkiaTextLayoutEngine text, Func<AssetId, ReadOnlyMemory<byte>?>? assets = null, RenderBudgets? budgets = null,
        Action<ShapeId, Exception>? onShapeFailure = null, Action<ShapeId, Exception>? onPreviewFailure = null, Func<bool>? antialiasing = null,
        Func<AssetId, RasterPixels?>? decodedAssets = null, Func<AssetId, bool>? backgroundPending = null, Action<AssetId>? pixelsConsumed = null,
        CancellationToken stop = default, Func<InkColors>? colors = null, Func<AssetId, SKImage?>? borrowedImages = null, Func<bool>? lightChrome = null,
        Func<Rgba?>? chromeAccent = null ) : this( text, new ImageSource( assets, decodedAssets, backgroundPending, pixelsConsumed, borrowedImages ), budgets,
        onShapeFailure, onPreviewFailure, antialiasing, stop, colors, lightChrome, chromeAccent )
    {
    }

    private readonly Func<bool> _antialiasing;

    private readonly Func<InkColors> _colors;

    /// <summary>Whether the chrome is painted in its light palette, as <c>ui.theme</c> asks.</summary>
    private readonly Func<bool> _lightChrome;

    private readonly Func<Rgba?> _chromeAccent;

    /// <summary>The frozen desktop the live rasters' halos were decided over.</summary>
    private FrozenBackground? _haloFrozen;

    private bool _imagesInvalidated;

    public CacheUsage PathUsage => _shapes.PathUsage;

    public CacheUsage ImageUsage => _shapes.ImageUsage;

    public CacheUsage RedactionUsage => _shapes.RedactionUsage;

    public long LiveRasterAllocatedBytes => _liveRasters.AllocatedBytes;

    public (CacheUsage Paths, CacheUsage Images, CacheUsage Text, CacheUsage Fonts, CacheUsage PressureRasters) CacheUsage =>
        (PathUsage, ImageUsage, _text.Usage, _text.FaceUsage, _shapes.PressureRasterUsage);

    public FrameResult Render( SKBitmap target, ImmutableArray<DisplayNode> nodes, Viewport viewport, float scale = 1, bool forceFull = false,
        bool transientView = false, double refreshHz = 60 )
    {
        _owner.Check( );
        try
        {
            return Compose( target, _thumbnails.WithFrames( nodes ), viewport, scale, forceFull, transientView, refreshHz );
        }
        catch
        {
            // A frame that throws may leave the raster painted part way, or moved without the view it shows; the next frame paints it all.
            _raster.Abandon( );
            _shapes.AbandonFrame( );

            throw;
        }
    }

    private FrameResult Compose( SKBitmap target, ImmutableArray<DisplayNode> nodes, Viewport viewport, float scale, bool forceFull, bool transientView,
        double refreshHz )
    {
        // A colour profile changes every colour the document was painted in, and the images and redactions painted from them.
        if ( _colors( ) is var colors && colors != _shapes.Colors )
        {
            _shapes.Colors = colors;
            _thumbnails.Colors = colors;
            _chrome.Colors = colors;
            InvalidateImages( );
            _liveRasters.Dispose( );
        }

        // So is a halo decided over another frozen desktop, under ink or text.
        if ( LooksBeneath( _shapes.Colors ) && viewport.Frozen != _haloFrozen )
        {
            _liveRasters.Dispose( );
        }

        _haloFrozen = viewport.Frozen;

        var imagesChanged = _imagesInvalidated;
        var antialiasing = _antialiasing( );
        var light = _lightChrome( );
        forceFull |= imagesChanged || antialiasing != _shapes.Antialiasing || light != _chrome.Light;
        _shapes.Antialiasing = antialiasing;
        _chrome.Light = light;
        forceFull |= _chrome.SetAccent( _chromeAccent( ) );
        _imagesInvalidated = false;
        PreparePageSnapshots( nodes, scale, colors, antialiasing );
        var started = Stopwatch.GetTimestamp( );
#if WAYSCRIBER_DIAGNOSTICS
        BeginMetrics( target, viewport );
#endif
        _text.BeginFrame( );
        ReadOnlyMemory<byte>? reviewPreview = null;
        foreach ( var node in nodes )
        {
            if ( node.Payload is ReviewVisual review )
            {
                reviewPreview = review.Preview;
            }
        }

        _chrome.RetainReview( reviewPreview );
        ValidateTarget( target, viewport, scale );
        RetireLiveRasterForDisplay( viewport, scale );

        var (visual, background) = Contents( nodes );
        _chrome.Shown = background;
        foreach ( var node in nodes )
        {
            if ( node.Key.Layer > NodeLayer.Document && node.Payload is Shape shape && ShapePainter.DependsOnBelow( shape ) )
            {
                throw new ArgumentException( "Dependent filters belong to the retained document layer.", nameof( nodes ) );
            }
        }

        var full = new Rect2( 0, 0, target.Width, target.Height );
        var adaptive = _viewPolicy.Choose( transientView, ( long ) target.Width * target.Height, refreshHz );
        if ( UseCachedView( target, visual, background, viewport, scale, transientView,
                forceFull, adaptive ) )
        {
            return MeasuredTransform( target, nodes, viewport, scale, started );
        }

        var (documentRegions, invalidated, nodesChanged, placed) = PrepareDocumentDamage( target, visual, background, viewport, scale, forceFull || adaptive,
            full );

        var regions = new DamageRegions( );
        regions.Add( documentRegions );
        if ( invalidated )
        {
            regions.Add( full );
        }

        ChromeDamage( nodes, viewport, scale, regions );
        ExpandChromeDamage( regions, nodes, viewport, scale, full );
        regions.Clamp( full );
        foreach ( var state in _targets.Values )
        {
            state.Pending.Add( regions );
        }

        if ( !_targets.TryGetValue( target, out var targetState ) )
        {
            targetState = new( target );
            targetState.Pending.Add( full );
            _targets.Add( target, targetState );
        }

        _raster.Ensure( target.Info );
        var backdropStarted = Stopwatch.GetTimestamp( );

        // A board placed afresh needs a picture's backdrop placed with it, as does a raster a held pan moved, which has none for where it went.
        UpdateBackgroundRaster( target.Info, background, viewport, scale, invalidated || imagesChanged || placed );
        var backdropMs = Stopwatch.GetElapsedTime( backdropStarted ).TotalMilliseconds;
#if WAYSCRIBER_DIAGNOSTICS
        _metrics = _metrics with { BackdropMs = backdropMs, Path = documentRegions.BoundsCover( full ) ? "sharp-full" : "sharp-partial" };
        var sharpStarted = Stopwatch.GetTimestamp( );
#endif

        documentRegions.Clamp( full );
        var repainted = documentRegions.Bounds is { };
        if ( repainted )
        {
            PaintDocumentRegions( visual, background, viewport, scale, documentRegions );
        }

#if WAYSCRIBER_DIAGNOSTICS
        _metrics = _metrics with { SharpPaintMs = Stopwatch.GetElapsedTime( sharpStarted ).TotalMilliseconds };
#endif

        var damage = targetState.Pending;
        damage.Clamp( full );
        var resultRegions = damage.ToImmutable( );
        var bounds = damage.Bounds;
        var paints = Composite( targetState.Canvas, nodes, viewport, scale, damage, target: target );
        damage.Clear( );
        RetainCaches( nodes, visual, background, viewport, nodesChanged );
        var inkVisible = false;
        foreach ( var node in nodes )
        {
            inkVisible |= node.Payload is InkVisual;
        }

        _shapes.EndFrame( inkVisible );
        _liveRasters.EndFrame( nodes );
        _previous = nodes;
        _visual = visual;
        _background = background;
        _viewport = viewport;
        _raster.Settle( viewport, scale );
        if ( documentRegions.Area == target.Width * ( double ) target.Height )
        {
            _viewPolicy.Sharp( Stopwatch.GetElapsedTime( started ).TotalMilliseconds, backdropMs, warm: _shapes.ReusedPressureRasters );
        }

        var result = new FrameResult( bounds, repainted, paints )
        {
            AdaptiveSharp = adaptive && repainted,
            Regions = resultRegions,
            DocumentRegions = documentRegions.ToImmutable( )
        };
#if WAYSCRIBER_DIAGNOSTICS
        return CompleteMetrics( result, started );
#else
        return result;
#endif
    }

    private void PreparePageSnapshots( ImmutableArray<DisplayNode> nodes, float scale, InkColors colors, bool antialiasing )
    {
        foreach ( var node in nodes )
        {
            if ( node.Payload is PageTransitionVisual transition )
            {
                _pageTransitions.Prepare( transition, scale, colors, antialiasing );

                return;
            }
        }

        _pageTransitions.DisposeSnapshots( );
    }

    private void ChromeDamage( ImmutableArray<DisplayNode> nodes, Viewport viewport, float scale, DamageRegions damage )
    {
#if WAYSCRIBER_DIAGNOSTICS
        var started = Stopwatch.GetTimestamp( );
#endif
        _oldNodes.Clear( );
        foreach ( var node in _previous )
        {
            _oldNodes.Add( node.Key, node );
        }

        for ( var index = 0; index < nodes.Length; index++ )
        {
            var node = nodes[index];
            if ( node.Key.Layer <= NodeLayer.Document )
            {
                _oldNodes.Remove( node.Key );

                continue;
            }

            if ( !_oldNodes.Remove( node.Key, out var old ) || old != node || index >= _previous.Length || _previous[index].Key != node.Key )
            {
                var rules = DamageFor( node.Payload );
                if ( old?.Language != node.Language || old?.Payload != node.Payload && !rules.KeepsText( old?.Payload, node.Payload ) )
                {
                    HoldChromeText( node.Key );
                }

                if ( rules.DamageChange( old, node, viewport, scale, damage ) )
                {
                    continue;
                }

                damage.Add( DeviceBounds( node, viewport, scale ) );
                if ( old is not null )
                {
                    damage.Add( DeviceBounds( old, viewport, scale ) );
                }
            }
        }

        foreach ( var old in _oldNodes.Values )
        {
            if ( old.Key.Layer > NodeLayer.Document )
            {
                RemoveChromeText( old.Key );
                if ( !DamageFor( old.Payload ).DamageChange( old, null, viewport, scale, damage ) )
                {
                    damage.Add( DeviceBounds( old, viewport, scale ) );
                }
            }
        }

#if WAYSCRIBER_DIAGNOSTICS
        _metrics = _metrics with { ChromeDamageMs = Stopwatch.GetElapsedTime( started ).TotalMilliseconds };
#endif
    }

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
            damage.Clip( canvas );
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
                if ( node.Key.Layer <= NodeLayer.Document || node.Payload is LoupeVisual || !damage.Overlaps( DeviceBounds( node, viewport, scale ) ) )
                {
                    continue;
                }

                if ( remap && !profileUiStarted && node.Key.Layer >= NodeLayer.Chrome )
                {
                    BeforeProfileUi( canvas, target, damage );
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
                    BeforeProfileUi( canvas, target, damage );
                }

                AfterProfileUi( canvas, target, damage );
            }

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
}
