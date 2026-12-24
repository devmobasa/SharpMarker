using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>One native context owns its paints, paths and decoded images. Domain geometry remains immutable.</summary>
public sealed partial class ShapePainter : IDisposable
{
    private readonly RenderOwner _owner = new( );

    private readonly FailedShapes _failed;

    private readonly ShapeGeometryCache _geometry;

    private readonly RedactionFilter _redaction;

    private readonly HaloSampler _halo;

    private readonly LiveInkPainter _liveInk;

    private readonly PressureRasters _pressure;

    private readonly PictureCopies _images;

    private readonly SkiaTextLayoutEngine _text;

    private readonly ShapeKindRegistry _kinds = KindCatalog.Create( );

    private readonly ShapeContext _context;

    /// <summary>Where this painter's images come from; it decodes, caches and disposes them unless the source lends them.</summary>
    private readonly IImageSource _source;

    private readonly SKPaint _paint = new( ) { IsAntialias = true };

    private readonly HashSet<ShapeId> _erased = [];

    private readonly HashSet<ShapeId> _retainedIds = [];

    private readonly HashSet<AssetId> _retainedImages = [];

    private ImmutableStack<ShapeId>? _eraseStack;

    /// <summary>The background picture or frozen desktop held decoded, waiting for its pixels, or none; moved only by <see cref="MoveBackdrop"/>.</summary>
    private BackgroundImageMemo _backdrop = BackgroundImageMemo.Nothing;

    private readonly CancellationToken _stop;

    public ShapePainter( SkiaTextLayoutEngine text, IImageSource images, RenderBudgets? budgets = null, Action<ShapeId, Exception>? onFailure = null,
        Action<ShapeId, Exception>? onPreviewFailure = null, CancellationToken stop = default )
    {
        _stop = stop;
        _source = images;
        _failed = new( onFailure, onPreviewFailure );
        _text = text;
        budgets ??= new( );
        if ( budgets is { Paths: <= 0 } or { Images: <= 0 } or { PressureRasters: < 0 } )
        {
            throw new ArgumentOutOfRangeException( nameof( budgets ) );
        }

        _geometry = new( budgets.Paths );
        _images = new( budgets.Images, reduces: images.Predecoded );
        _context = new( text, _ => null );
        Covers = new( this );
        _redaction = new( this, stop );
        _halo = new( this, _kinds, _context );
        _liveInk = new( this, _halo );
        _pressure = new( this, budgets.PressureRasters );
    }

    /// <summary>A painter whose image source is made of these callbacks, any of them absent, as <see cref="ImageSource"/> makes it.</summary>
    public ShapePainter( SkiaTextLayoutEngine text, Func<AssetId, ReadOnlyMemory<byte>?>? assets = null, RenderBudgets? budgets = null,
        Action<ShapeId, Exception>? onFailure = null, Action<ShapeId, Exception>? onPreviewFailure = null, Func<AssetId, RasterPixels?>? decodedAssets = null,
        Action<AssetId>? pixelsConsumed = null, Func<AssetId, bool>? imagePending = null, CancellationToken stop = default,
        Func<AssetId, SKImage?>? borrowedImages = null ) : this( text, new ImageSource( assets, decodedAssets, imagePending, pixelsConsumed, borrowedImages ),
        budgets, onFailure, onPreviewFailure, stop )
    {
    }

    public bool Antialiasing
    {
        get => _paint.IsAntialias;
        set
        {
            _paint.IsAntialias = value;
            _liveInk.Antialiasing = value;
        }
    }

    /// <summary>The redactions of the document this painter paints, which halos and filters must not read through.</summary>
    internal RedactionCovers Covers { get; }

    /// <summary>Whether the view decides halos from what lies beneath: halos under ink, or text halos that contrast with the background.</summary>
    internal bool LooksBeneath => Colors.Rimmed || Colors.TextHaloOverBackground;

    /// <summary>The paper tiles this painter repeats, and the composer that owns it repeats under the document.</summary>
    internal PaperTiles Paper { get; } = new( );

    /// <summary>The images of the PDF this painter draws a page of, which cuts each image to what the page shows; null on screen.</summary>
    internal PdfImages? Pdf { get; set; }

    /// <summary>
    /// The background the drawing is painted over, as shown. Ink colours, a highlighter's opacity, halos, text halos and the filters of
    /// redactions all answer to it.
    /// </summary>
    internal Backdrop Background { get; private set; } = Backdrop.Live;

    /// <summary>The view the drawing is painted in, whose frozen desktop and desktop area lie beneath it where the background is live.</summary>
    internal Viewport View { get; private set; } = new( new( 400, 300 ) );

    /// <summary>Sets what the next paint is painted over: the background as shown and the view.</summary>
    internal void PaintOver( Backdrop background, Viewport view )
    {
        Background = background;
        View = view;
        _images.ShowAt( view.Zoom );
    }

    /// <summary>
    /// The colour profile the drawing is shown in, and its halo; every ink colour passes through it, so contrast choices follow what is shown. A
    /// change of halo changes how far shapes paint, so their bounds and halos are worked out again.
    /// </summary>
    public InkColors Colors
    {
        get => _colors;
        set
        {
            if ( value.Rimmed != _colors.Rimmed || value.RimmedEverywhere != _colors.RimmedEverywhere )
            {
                _geometry.ForgetBounds( );
                _geometry.ForgetResolvedPreviews( );
                _halo.ForgetHalos( );
                _liveInk.ForgetHalos( );
            }

            _colors = value;
        }
    }

    private InkColors _colors = InkColors.AsDrawn;

    public CacheUsage PathUsage
    {
        get
        {
            var paths = _geometry.PathUsage;
            var live = LiveInkPainter.Add( _liveInk.Usage, _halo.LiveStretches );

            return new( paths.Entries + live.Entries, paths.Bytes + live.Bytes );
        }
    }

    public CacheUsage ImageUsage => _images.Usage;

    public CacheUsage RedactionUsage => _redaction.Usage;

    public CacheUsage PressureRasterUsage => _pressure.Usage;

    internal int PressureRasterBuilds => _pressure.Builds;

    internal long PressureScratchBytes => _pressure.ScratchBytes;

    /// <summary>Whether the frame that ended last laid a committed pressure stroke down from a kept image.</summary>
    internal bool ReusedPressureRasters => _pressure.Reused;

    /// <summary>Ends a frame the composer abandoned because it threw.</summary>
    internal void AbandonFrame( ) => _pressure.Abandon( );
}
