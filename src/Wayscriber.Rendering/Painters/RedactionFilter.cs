using System.Collections.Immutable;
using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Canvas;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Rendering.Painters;

/// <summary>
/// A redaction as its painter draws it: black out and secure fill their area, and blur and pixelate filter what lies below them, the
/// background and the shapes under them in the document being painted. What a filter made is kept until anything it read changes, one image for
/// each redaction at each scale it is painted at. The shapes below are painted by the painter that owns this filter.
/// </summary>
/// <remarks>
/// While a preview moves something beneath it, a filter is worked out again for every frame, and does so at a fraction of the scale: with blocks
/// as large on the screen as ever, so that it shows no more than at full scale, but from far fewer pixels. The first frame without the preview
/// has the filter at full scale.
/// </remarks>
internal sealed class RedactionFilter( ShapePainter painter, CancellationToken stop ) : IDisposable
{
    private readonly struct PrefixKey( ImmutableArray<DisplayNode> nodes, int count ) : IEquatable<PrefixKey>
    {
        private ImmutableArray<DisplayNode> Nodes { get; } = nodes;

        private int Count { get; } = count;

        public bool Equals( PrefixKey other )
        {
            if ( Count != other.Count )
            {
                return false;
            }

            if ( Nodes == other.Nodes )
            {
                return true;
            }

            for ( var index = 0; index < Count; index++ )
            {
                if ( !ReferenceEquals( Nodes[index].Payload, other.Nodes[index].Payload ) )
                {
                    return false;
                }
            }

            return true;
        }

        public override bool Equals( object? obj ) => obj is PrefixKey key && Equals( key );

        public override int GetHashCode( ) => Count;
    }

    internal static float Padding( float strength )
    {
        var normalized = (Math.Clamp( strength, 1, 50 ) - 1) / 49;
        var primary = MathF.Round( 8 + 28 * MathF.Pow( normalized, .6f ), MidpointRounding.AwayFromZero );
        var secondary = Math.Clamp( MathF.Round( primary * (1.28f + .32f * normalized), MidpointRounding.AwayFromZero ), primary + 2, 52 );

        return MathF.Max( secondary * 2, 12 );
    }

    /// <summary>All that a filter reads; an image made for one key is that of any equal key.</summary>
    /// <param name="Preview">The preview, when it changes anything the filter samples; one that only moves the redaction is in its shape.</param>
    /// <param name="Reduction">The part of the scale the filter works at, along each side.</param>
    private sealed record RedactionKey(
        RedactionShape Shape,
        PrefixKey Prefix,
        ShapePreviewVisual? Preview,
        Backdrop Background,
        Rect2 DesktopArea,
        FrozenBackground? Frozen,
        float Reduction,
        bool Antialiasing,
        RedactionStack? Covers );

    /// <summary>A redaction at one scale: itself on the screen, and once more in the sample of a redaction above it.</summary>
    private readonly record struct RedactionSlot( ShapeId Shape, float Scale );

    private sealed record FilteredImage( RedactionKey Key, SKImage Image, SKRect Area ) : IDisposable
    {
        public void Dispose( ) => Image.Dispose( );
    }

    /// <summary>How many times smaller, along each side, a filter works while something beneath it moves.</summary>
    private const float MotionDivisor = 4;

    /// <summary>
    /// How far, in pixels of a reduced sample, a redaction that hides content is painted past its edge. A pixel on the edge would mix some of
    /// the hidden content in, and there it covers several pixels of the screen; half a pixel's diagonal is 0.71.
    /// </summary>
    private const float HidingMargin = 1.5f;

    /// <summary>How wide a smooth border is, in the scene.</summary>
    private const float SmoothBorder = 1;

    /// <summary>
    /// The least width of a border that is not smoothed, in device pixels. The clip keeps its inner half, and with half a pixel or less there the
    /// right and bottom sides of a redaction at whole pixels would not show.
    /// </summary>
    private const float HardBorderPixels = 2;

    private readonly NativeCache<RedactionSlot, FilteredImage> _redactions = new( 64L * 1024 * 1024, keepsFrame: true );

    private readonly FilterMotion _motion = new( painter );

    /// <summary>The part of the scale that the sample being painted is reduced to; whole outside one.</summary>
    private float _reduction = 1;

    private readonly FilterBlocks _blocks = new( stop );

    /// <summary>How many redactions' samples are being painted, one inside another; a redaction painted into one keeps replacing.</summary>
    private int _samplesInProgress;

    /// <summary>The document being painted, whose shapes below a redaction its filter samples; none outside a paint of a document.</summary>
    internal DocumentVisual? Document { get; set; }

    /// <summary>How many of the document's shapes lie below the one being painted, which are all a filter may sample.</summary>
    private int Below
    {
        get => painter.Covers.Below;
        set => painter.Covers.Below = value;
    }

    internal CacheUsage Usage => _redactions.Usage;

    internal void Paint( SKCanvas canvas, RedactionShape shape, Rect2 local )
    {
        using var scope = new CanvasScope( canvas );
        var matrix = canvas.TotalMatrix;
        var scale = MathF.Sqrt( matrix.ScaleX * matrix.ScaleX + matrix.SkewY * matrix.SkewY );
        var margin = RedactionKind.HidesContent( shape ) ? MarginAt( scale ) : 0;
        var bounds = RenderPrimitives.Rect( local.Inflate( margin ) );
        using var builder = new SKPathBuilder( );
        if ( shape.Area.Kind == RedactionAreaKind.Ellipse )
        {
            builder.AddOval( bounds );
        }
        else
        {
            builder.AddRect( bounds );
        }

        using var path = builder.Detach( );
        canvas.ClipPath( path, antialias: true );
        using var replace = new SKPaint { BlendMode = SKBlendMode.Src, IsAntialias = true };
        var waiting = shape.Mode is RedactionMode.Blur or RedactionMode.Pixelate && WaitsForPixels;
        if ( shape.Mode is RedactionMode.BlackOut or RedactionMode.Secure || waiting )
        {
            replace.Color = RenderPrimitives.Color( RedactionKind.Fill( shape.Mode ) ?? RedactionKind.SecureFill );
            canvas.DrawRect( bounds, replace );
        }
        else
        {
            var filtered = RedactionImage( shape, local, scale / _reduction );
            replace.BlendMode = ImageBlend( shape.Mode );
            var sampling = new SKSamplingOptions( shape.Mode == RedactionMode.Pixelate ? SKFilterMode.Nearest : SKFilterMode.Linear );
            canvas.DrawImage( filtered.Image, MappedArea( bounds, filtered.Area ), sampling, replace );
        }

        replace.BlendMode = SKBlendMode.SrcOver;
        replace.Color = shape.Mode == RedactionMode.Secure || waiting ? new SKColor( 140, 146, 158 ) : new SKColor( 90, 95, 105 );
        replace.Style = SKPaintStyle.Stroke;
        replace.IsAntialias = SmoothsBorder( shape );
        replace.StrokeWidth = replace.IsAntialias ? SmoothBorder : MathF.Max( SmoothBorder, HardBorderPixels / scale );
        using var dashes = waiting ? SKPathEffect.CreateDash( [5, 4], 0 ) : null;
        replace.PathEffect = dashes;
        canvas.DrawPath( path, replace );
    }

    /// <summary>
    /// Whether the border is smoothed. Only the border of a visual redaction follows the setting, and not in the sample of a redaction above it,
    /// where a hard border would be too strong at a reduced scale. The fill, the image and the clip are always smoothed.
    /// </summary>
    private bool SmoothsBorder( RedactionShape shape ) => RedactionKind.HidesContent( shape ) || _samplesInProgress > 0 || painter.Antialiasing;

    /// <summary>How far past its edge a redaction that hides content is painted at this scale, in the scene; nothing outside a reduced sample.</summary>
    private float MarginAt( float scale ) => _reduction < 1 ? HidingMargin / scale : 0;

    /// <summary>
    /// Over the live desktop with nothing frozen, a blur has no pixels to soften. It covers its area like Secure, outlined in
    /// dashes, until the next freeze, so what it hides stays hidden.
    /// </summary>
    private bool WaitsForPixels => painter.Background.IsLive && painter.View.Frozen is null;

    /// <summary>
    /// A pixelated image is opaque everywhere, because it is processed over black, so drawing it over what lies below gives the pixels that
    /// replacing with it gives, but for a level or two on the antialiased edge; Skia draws over several times faster than it replaces once
    /// the image is not at whole device pixels. Inside another redaction's sample it still replaces, so the redaction above samples exactly
    /// the pixels it always did. A blurred image is sampled linearly, where the faster draw rounds differently inside the image, so it
    /// always replaces.
    /// </summary>
    private SKBlendMode ImageBlend( RedactionMode mode ) => mode == RedactionMode.Pixelate && _samplesInProgress == 0 ? SKBlendMode.SrcOver : SKBlendMode.Src;

    /// <summary>Whether the filter at a place in the document works at a reduced scale, as the preview changes something it samples.</summary>
    internal bool IsReduced( DocumentVisual document, int index, float scale ) =>
        document.Preview is { } preview &&
        _motion.ShownFilter( ( Shape ) document.Nodes[index].Payload, preview ) is { } filter &&
        _motion.Reaches( document, index, SampleOf( filter, scale ), scale );

    /// <summary>Where the filter of a redaction drawn at <paramref name="scale"/> samples, in the scene: its area and a blur's margin around it.</summary>
    internal static Rect2 SampleOf( RedactionShape shape, float scale )
    {
        var local = RedactionKind.LocalArea( shape );
        var plan = Plan( shape, local.Width, local.Height, scale );

        return shape
            .Placement.Transform( local )
            .Transform( local.Inflate( plan.Pad / plan.Factor ) );
    }

    /// <param name="scale">Device pixels for each unit of the scene when nothing is reduced.</param>
    private FilteredImage RedactionImage( RedactionShape shape, Rect2 local, float scale )
    {
        var document = Document;
        shape = FilterMotion.Placed( shape, document?.Preview );
        var moving = document is not null && _motion.Reaches( document, Below, SampleOf( shape, scale ), scale );

        // A redaction in another's sample works at that sample's scale, so that both are as they would be at full scale.
        var reduction = moving && _samplesInProgress == 0 ? MotionReduction( shape ) : _reduction;
        var key = new RedactionKey( shape, new( document?.Nodes ?? [], Below ), moving ? document!.Preview : null, painter.Background,
            painter.View.DesktopArea, painter.View.Frozen, reduction, painter.Antialiasing, painter.Covers.HidingAbove );

        var slot = new RedactionSlot( shape.Id, scale );
        if ( _redactions.TryGet( slot, out var kept ) && kept.Key == key )
        {
            return kept;
        }

        var blocks = ProcessRedaction( key, local, scale );
        var filtered = new FilteredImage( key, blocks.Image, blocks.Area );
        _redactions.Put( slot, filtered, ( long ) blocks.Image.Width * blocks.Image.Height * 4 );

        return filtered;
    }

    private static SKRect MappedArea( SKRect bounds, SKRect area ) => new(
        bounds.Left + area.Left * bounds.Width,
        bounds.Top + area.Top * bounds.Height,
        bounds.Left + area.Right * bounds.Width,
        bounds.Top + area.Bottom * bounds.Height );

    /// <summary>
    /// The part of the scale a filter works at while something beneath it moves. A pixelation's blocks stay whole pixels of its sample, so they
    /// keep their size and place on the screen.
    /// </summary>
    private static float MotionReduction( RedactionShape shape )
    {
        if ( shape.Mode == RedactionMode.Blur )
        {
            return 1 / MotionDivisor;
        }

        var block = Plan( shape, shape.Area.Size.Width, shape.Area.Size.Height, 1 ).Blocks.Side;

        return MathF.Ceiling( block / MotionDivisor ) / block;
    }

    private BlockImage ProcessRedaction( RedactionKey key, Rect2 local, float scale )
    {
        var shape = key.Shape;
        var plan = Plan( shape, local.Width, local.Height, scale );
        using var source = RenderBelow( key, local, plan );
        var average = shape.Mode == RedactionMode.Blur
            ? _blocks.Average( source, Sampled( plan, key.Reduction ) )
            : SKColors.Black;

        return _blocks.Build( source, plan.Blocks, key.Reduction, plan.Normalized, plan.Width, plan.Height, plan.Pad, average );
    }

    /// <summary>The pixels of a sample that lie on the redaction itself rather than on the margin around it.</summary>
    private static SKRectI Sampled( FilterPlan plan, float reduction )
    {
        var area = SKRect.Create( plan.Pad * reduction, plan.Pad * reduction, plan.Width * reduction, plan.Height * reduction );

        return SKRectI.Ceiling( area, outwards: true );
    }

    /// <param name="Factor">The scale the filter works at, which is also that of its sample unless that is reduced.</param>
    /// <param name="Pad">How many pixels around the output a blur samples.</param>
    private readonly record struct FilterPlan( float Normalized, float Factor, int Width, int Height, int Pad, BlockGrid Blocks );

    /// <summary>
    /// How a blur or pixelate filter works on a redaction <paramref name="width"/> by <paramref name="height"/> drawn at
    /// <paramref name="scale"/>: its strength, its block sizes, the scale it samples at, capped so its output stays within 8 megapixels, the
    /// output's size and the padding a blur samples around it.
    /// </summary>
    private static FilterPlan Plan( RedactionShape shape, float width, float height, float scale )
    {
        var strength = Math.Clamp( shape.Strength, 1, 50 );
        var normalized = (strength - 1) / 49;
        var primary = MathF.Round( 8 + 28 * MathF.Pow( normalized, .6f ), MidpointRounding.AwayFromZero );
        var secondary = Math.Clamp( MathF.Round( primary * (1.28f + .32f * normalized), MidpointRounding.AwayFromZero ), primary + 2, 52 );
        var padding = shape.Mode == RedactionMode.Blur ? MathF.Max( secondary * 2, 12 ) : 0;
        var factor = MathF.Min( scale, MathF.Min( MathF.Sqrt( 8_000_000f / (width * height) ), MathF.Min( 16176 / width, 16176 / height ) ) );

        var outputWidth = Math.Max( 1, ( int ) MathF.Ceiling( width * factor ) );
        var outputHeight = Math.Max( 1, ( int ) MathF.Ceiling( height * factor ) );
        var pad = ( int ) MathF.Ceiling( padding );
        var blocks = shape.Mode == RedactionMode.Blur
            ? FilterBlocks.Averaged( outputWidth + 2 * pad, outputHeight + 2 * pad, primary, secondary )
            : FilterBlocks.Pixelated( normalized );

        return new( normalized, factor, outputWidth, outputHeight, pad, blocks );
    }

    /// <summary>
    /// The most bytes a blur or pixelate redaction's filter holds at once at <paramref name="scale"/>, for a caller that budgets them: the
    /// sampling bitmap and either the compact block bitmap (for pixelation) or the block reductions and output bitmap (for blur); zero for a
    /// redaction that filters nothing.
    /// </summary>
    internal static long FilterBytes( Shape shape, float scale )
    {
        if ( shape is not RedactionShape { Mode: RedactionMode.Blur or RedactionMode.Pixelate } redaction )
        {
            return 0;
        }

        var plan = Plan( redaction, redaction.Area.Size.Width, redaction.Area.Size.Height, scale );
        var sample = ( long ) (plan.Width + 2 * plan.Pad) * (plan.Height + 2 * plan.Pad) * 4;

        return BlockBytes( plan ) + sample;
    }

    private static long BlockBytes( FilterPlan plan )
    {
        if ( plan.Blocks.Side > 0 )
        {
            var width = Math.Max( 1, (plan.Width + plan.Blocks.Side - 1) / plan.Blocks.Side );
            var height = Math.Max( 1, (plan.Height + plan.Blocks.Side - 1) / plan.Blocks.Side );

            return ( long ) width * height * 4;
        }

        var first = ( long ) plan.Blocks.First.Width * plan.Blocks.First.Height * 4;
        var second = ( long ) plan.Blocks.Second.Width * plan.Blocks.Second.Height * 4;
        var output = ( long ) plan.Width * plan.Height * 4;

        return first + second + output;
    }

    /// <summary>
    /// What lies below a redaction, for its filter: the background and the shapes under it, with whatever a redaction above it hides filled, so
    /// that no trace of that spreads into the part of the filter that shows.
    /// </summary>
    private SKImage RenderBelow( RedactionKey key, Rect2 local, FilterPlan plan )
    {
        var width = ( int ) MathF.Ceiling( (plan.Width + 2 * plan.Pad) * key.Reduction );
        var height = ( int ) MathF.Ceiling( (plan.Height + 2 * plan.Pad) * key.Reduction );
        using var scratch = FilterBlocks.CreateBitmap( width, height );
        using ( var canvas = new SKCanvas( scratch ) )
        {
            canvas.Clear( SKColors.Transparent );
            canvas.Scale( key.Reduction );
            canvas.Translate( plan.Pad, plan.Pad );
            canvas.Scale( plan.Factor );
            var placement = key.Shape.Placement.Transform( local );
            placement.TryInverse( out var inverse );

            var matrix = new SKMatrix( inverse.M11, inverse.M21, inverse.Dx, inverse.M12, inverse.M22, inverse.Dy,
                0, 0, 1 );

            canvas.Concat( matrix );
            var sample = placement.Transform( local.Inflate( plan.Pad / plan.Factor ) );

            PaintPrefixBackground( canvas, sample );
            var document = Document;
            var limit = Below;
            var enclosing = _reduction;
            _reduction = key.Reduction;
            _samplesInProgress++;
            try
            {
                if ( document is not null )
                {
                    PaintBelow( canvas, document, limit, sample );
                }

                Below = limit;
                painter.Covers.FillAbove( canvas, MarginAt( plan.Factor * key.Reduction ) );
            }
            finally
            {
                _reduction = enclosing;
                _samplesInProgress--;
            }
        }

        return FilterBlocks.ToImage( scratch );
    }

    /// <summary>Paints the first <paramref name="limit"/> shapes of the document that reach into <paramref name="sample"/>.</summary>
    private void PaintBelow( SKCanvas canvas, DocumentVisual document, int limit, Rect2 sample )
    {
        for ( var index = 0; index < limit; index++ )
        {
            stop.ThrowIfCancellationRequested( );
            var below = ( Shape ) document.Nodes[index].Payload;
            if ( painter.PreviewBounds( below, document.Preview ) is { } bounds && bounds.Intersect( sample ) is not null )
            {
                Below = index;
                painter.Paint( canvas, below, document.Preview );
            }
        }
    }

    /// <param name="sample">Where the filter samples, in the scene: the redaction and its blur's margin.</param>
    private void PaintPrefixBackground( SKCanvas canvas, Rect2 sample )
    {
        var background = painter.Background;
        var image = background.Picture;

        // A board, or a picture's underlay: its colour, and the board's paper when it takes the board's colour.
        BoardPainter.Paint( canvas, background, tiles: painter.Paper );
        var asset = image?.Asset ?? (background.IsLive ? painter.View.Frozen?.Asset : null);
        if ( asset is { } id )
        {
            var destination = RenderPrimitives.Rect( image?.Frame ?? painter.View.DesktopArea );

            painter.PaintBackgroundImage( canvas, id, destination );
        }

        if ( image is null && background.IsLive )
        {
            PaintNeighbourTiles( canvas, sample );
        }
    }

    /// <summary>
    /// A freeze of every monitor lends a filter near this monitor's edge its neighbours' frozen pixels, placed where those monitors stand
    /// beside it, so a redaction across a seam blurs and pixelates one continuous desktop rather than nothing past the edge. Only tiles the
    /// filter reaches are drawn.
    /// </summary>
    private void PaintNeighbourTiles( SKCanvas canvas, Rect2 sample )
    {
        if ( painter.View.Frozen is not { Shown: { } shown } frozen )
        {
            return;
        }

        var desktop = painter.View.DesktopArea;
        var shift = new Vector2( desktop.Left - shown.Area.Left, desktop.Top - shown.Area.Top );
        foreach ( var tile in frozen.Tiles )
        {
            var area = tile.Area.Translate( shift );
            if ( tile.Asset != shown.Asset && area.Intersect( sample ) is not null )
            {
                painter.PaintNeighbourTile( canvas, tile.Asset, RenderPrimitives.Rect( area ) );
            }
        }
    }

    /// <summary>Lets go of the document the last paint sampled, as a frame or a snapshot ends.</summary>
    internal void EndPaint( ) => Document = null;

    internal void Trim( ) => _redactions.Trim( );

    /// <summary>Lets go of every processed redaction, as when the pixels below them change.</summary>
    internal void ForgetProcessed( )
    {
        _redactions.Dispose( );
    }

    public void Dispose( ) => ForgetProcessed( );
}
