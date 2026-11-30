using System.Collections.Immutable;
using System.Numerics;
using System.Runtime.InteropServices;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering.Painters;

/// <summary>
/// A redaction as its painter draws it: black out and secure fill their area, and blur and pixelate filter what lies below them, the
/// background and the shapes under them in the document being painted, kept for the last eight they processed. The shapes below are
/// painted by the painter that owns this filter.
/// </summary>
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

    private sealed record RedactionKey(
        RedactionShape Shape,
        PrefixKey Prefix,
        ShapePreviewVisual? Preview,
        Backdrop Background,
        Rect2 DesktopArea,
        FrozenBackground? Frozen,
        float Scale );

    private readonly NativeCache<RedactionKey, SKImage> _redactions = new( 64L * 1024 * 1024 );

    private readonly LinkedList<RedactionKey> _redactionOrder = new( );

    /// <summary>How many redactions' samples are being painted, one inside another; a redaction painted into one keeps replacing.</summary>
    private int _samplesInProgress;

    /// <summary>The document being painted, whose shapes below a redaction its filter samples; none outside a paint of a document.</summary>
    internal DocumentVisual? Document { get; set; }

    /// <summary>How many of the document's shapes lie below the one being painted, which are all a filter may sample.</summary>
    internal int Below { get; set; }

    internal CacheUsage Usage => _redactions.Usage;

    internal void Paint( SKCanvas canvas, RedactionShape shape, Rect2 local )
    {
        using var scope = new CanvasScope( canvas );
        var bounds = RenderPrimitives.Rect( local );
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
            replace.Color = shape.Mode == RedactionMode.BlackOut ? SKColors.Black : new SKColor( 28, 31, 38 );
            canvas.DrawRect( bounds, replace );
        }
        else
        {
            var matrix = canvas.TotalMatrix;
            var scale = MathF.Sqrt( matrix.ScaleX * matrix.ScaleX + matrix.SkewY * matrix.SkewY );
            var image = RedactionImage( shape, local, scale );
            replace.BlendMode = ImageBlend( shape.Mode );
            canvas.DrawImage( image, bounds, new SKSamplingOptions( shape.Mode == RedactionMode.Pixelate ? SKFilterMode.Nearest : SKFilterMode.Linear ),
                replace );
        }

        replace.BlendMode = SKBlendMode.SrcOver;
        replace.Color = shape.Mode == RedactionMode.Secure || waiting ? new SKColor( 140, 146, 158 ) : new SKColor( 90, 95, 105 );
        replace.Style = SKPaintStyle.Stroke;
        replace.StrokeWidth = 1;
        using var dashes = waiting ? SKPathEffect.CreateDash( [5, 4], 0 ) : null;
        replace.PathEffect = dashes;
        canvas.DrawPath( path, replace );
    }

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

    private ShapePreviewVisual? RelevantRedactionPreview( RedactionShape shape, DocumentVisual? document )
    {
        if ( document?.Preview is not { } preview )
        {
            return null;
        }

        if ( painter.PreviewTargets( preview, shape.Id ) )
        {
            return preview;
        }

        for ( var index = 0; index < Below; index++ )
        {
            if ( document.Nodes[index].Payload is Shape below && painter.PreviewTargets( preview, below.Id ) )
            {
                return preview;
            }
        }

        return null;
    }

    private SKImage RedactionImage( RedactionShape shape, Rect2 local, float scale )
    {
        var document = Document;
        var key = new RedactionKey( shape, new( document?.Nodes ?? [], Below ), RelevantRedactionPreview( shape, document ), painter.Background,
            painter.View.DesktopArea, painter.View.Frozen, scale );

        if ( _redactions.TryGet( key, out var cached ) )
        {
            _redactionOrder.Remove( key );
            _redactionOrder.AddLast( key );

            return cached;
        }

        var result = ProcessRedaction( shape, local, scale );
        _redactionOrder.Remove( key );
        _redactions.Put( key, result, ( long ) result.Width * result.Height * 4 );
        _redactionOrder.AddLast( key );
        while ( _redactionOrder.Count > 8 )
        {
            _redactions.Remove( _redactionOrder.First!.Value );
            _redactionOrder.RemoveFirst( );
        }

        return result;
    }

    private SKImage ProcessRedaction( RedactionShape shape, Rect2 local, float scale )
    {
        if ( Document?.Preview is MoveVisual move && move.Targets.Contains( shape.Id ) )
        {
            shape = shape with { Placement = shape.Placement with { Origin = shape.Placement.Origin + move.Offset } };
        }

        var (normalized, primary, secondary, factor, width, height, pad) = Plan( shape, local.Width, local.Height, scale );
        using var output = CreateSurface( width, height );
        using var source = RenderBelow( shape, local, factor, width, height, pad );
        var average = shape.Mode == RedactionMode.Blur ? Average( source, new( pad, pad, pad + width, pad + height ) ) : SKColors.Black;
        output.Canvas.Clear( SKColors.Black );
        PaintProcessed( output.Canvas, source, shape.Mode, normalized, primary, secondary,
            pad, width, height, average );

        stop.ThrowIfCancellationRequested( );

        return output.Snapshot( );
    }

    /// <summary>
    /// How a blur or pixelate filter works on a redaction <paramref name="width"/> by <paramref name="height"/> drawn at
    /// <paramref name="scale"/>: its strength, its block sizes, the scale it samples at, capped so its output stays within 8 megapixels, the
    /// output's size and the padding a blur samples around it.
    /// </summary>
    private static (float Normalized, float Primary, float Secondary, float Factor, int Width, int Height, int Pad) Plan( RedactionShape shape, float width,
        float height, float scale )
    {
        var strength = Math.Clamp( shape.Strength, 1, 50 );
        var normalized = (strength - 1) / 49;
        var primary = MathF.Round( 8 + 28 * MathF.Pow( normalized, .6f ), MidpointRounding.AwayFromZero );
        var secondary = Math.Clamp( MathF.Round( primary * (1.28f + .32f * normalized), MidpointRounding.AwayFromZero ), primary + 2, 52 );
        var padding = shape.Mode == RedactionMode.Blur ? MathF.Max( secondary * 2, 12 ) : 0;
        var factor = MathF.Min( scale, MathF.Min( MathF.Sqrt( 8_000_000f / (width * height) ), MathF.Min( 16176 / width, 16176 / height ) ) );

        return (normalized, primary, secondary, factor, Math.Max( 1, ( int ) MathF.Ceiling( width * factor ) ),
            Math.Max( 1, ( int ) MathF.Ceiling( height * factor ) ), ( int ) MathF.Ceiling( padding ));
    }

    /// <summary>
    /// The most bytes a blur or pixelate redaction's filter holds at once at <paramref name="scale"/>, for a caller that budgets them: the
    /// output and the snapshot kept of it, the sampling surface, its snapshot and the copy averaged or cut into blocks; zero for a redaction
    /// that filters nothing.
    /// </summary>
    internal static long FilterBytes( Shape shape, float scale )
    {
        if ( shape is not RedactionShape { Mode: RedactionMode.Blur or RedactionMode.Pixelate } redaction )
        {
            return 0;
        }

        var (_, _, _, _, width, height, pad) = Plan( redaction, redaction.Area.Size.Width, redaction.Area.Size.Height, scale );

        return 2L * width * height * 4 + 3L * (width + 2 * pad) * (height + 2 * pad) * 4;
    }

    private SKImage RenderBelow( RedactionShape shape, Rect2 local, float factor, int width, int height, int pad )
    {
        using var scratch = CreateSurface( width + 2 * pad, height + 2 * pad );
        var canvas = scratch.Canvas;
        canvas.Clear( SKColors.Transparent );
        canvas.Translate( pad, pad );
        canvas.Scale( factor );
        shape
            .Placement.Transform( local )
            .TryInverse( out var inverse );

        var matrix = new SKMatrix( inverse.M11, inverse.M21, inverse.Dx, inverse.M12, inverse.M22, inverse.Dy,
            0, 0, 1 );

        canvas.Concat( matrix );
        var sample = shape
            .Placement.Transform( local )
            .Transform( local.Inflate( pad / factor ) );

        PaintPrefixBackground( canvas, sample );
        var document = Document;
        var limit = Below;
        if ( document is not null )
        {
            _samplesInProgress++;
            try
            {
                PaintBelow( canvas, document, limit, sample );
            }
            finally
            {
                _samplesInProgress--;
            }
        }

        Below = limit;

        return scratch.Snapshot( );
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
        var shift = new Domain.Vector2( desktop.Left - shown.Area.Left, desktop.Top - shown.Area.Top );
        foreach ( var tile in frozen.Tiles )
        {
            var area = tile.Area.Translate( shift );
            if ( tile.Asset != shown.Asset && area.Intersect( sample ) is not null )
            {
                painter.PaintBackgroundImage( canvas, tile.Asset, RenderPrimitives.Rect( area ) );
            }
        }
    }

    private SKColor Average( SKImage source, SKRectI region )
    {
        using var pixels = new SKBitmap( source.Width, source.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        source.ReadPixels( pixels.Info, pixels.GetPixels( ), pixels.RowBytes, 0, 0 );

        return Average( pixels, region );
    }

    private SKColor Average( SKBitmap pixels, SKRectI region )
    {
        var bytes = pixels.GetPixelSpan( );
        var mask = new Vector<uint>( 255 );
        long red = 0;
        long green = 0;
        long blue = 0;
        long alpha = 0;
        for ( var y = region.Top; y < region.Bottom; y++ )
        {
            stop.ThrowIfCancellationRequested( );
            var row = MemoryMarshal.Cast<byte, uint>( bytes.Slice( y * pixels.RowBytes + region.Left * 4, region.Width * 4 ) );
            var r = Vector<uint>.Zero;
            var g = Vector<uint>.Zero;
            var b = Vector<uint>.Zero;
            var a = Vector<uint>.Zero;
            var x = 0;
            for ( ; x <= row.Length - Vector<uint>.Count; x += Vector<uint>.Count )
            {
                var packed = new Vector<uint>( row.Slice( x ) );
                b += packed & mask;
                g += (packed >> 8) & mask;
                r += (packed >> 16) & mask;
                a += packed >> 24;
            }

            red += Vector.Sum( r );
            green += Vector.Sum( g );
            blue += Vector.Sum( b );
            alpha += Vector.Sum( a );
            for ( ; x < row.Length; x++ )
            {
                var packed = row[x];
                blue += packed & 255;
                green += (packed >> 8) & 255;
                red += (packed >> 16) & 255;
                alpha += packed >> 24;
            }
        }

        return alpha == 0 ? SKColors.Black : new SKColor( ( byte ) (red * 255 / alpha), ( byte ) (green * 255 / alpha), ( byte ) (blue * 255 / alpha) );
    }

    private static SKImage Reduced( SKImage source, float divisor )
    {
        var width = Math.Max( 1, ( int ) MathF.Ceiling( source.Width / divisor ) );
        var height = Math.Max( 1, ( int ) MathF.Ceiling( source.Height / divisor ) );
        using var surface = CreateSurface( width, height );
        surface.Canvas.DrawImage( source, SKRect.Create( width, height ), new SKSamplingOptions( SKFilterMode.Linear ) );

        return surface.Snapshot( );
    }

    private static SKSurface CreateSurface( int width, int height )
    {
        var surface = SKSurface.Create( new SKImageInfo( width, height, SKColorType.Bgra8888, SKAlphaType.Premul ) );
        if ( surface is null )
        {
            throw new InvalidOperationException( "Unable to allocate a redaction surface." );
        }

        return surface;
    }

    private void PaintProcessed( SKCanvas canvas, SKImage source, RedactionMode mode, float normalized, float primary, float secondary, int pad, int width,
        int height, SKColor average )
    {
        if ( mode == RedactionMode.Pixelate )
        {
            PaintPixelBlocks( canvas, source, MathF.Round( 4 + 44 * normalized, MidpointRounding.AwayFromZero ) );

            return;
        }

        var block = primary;
        using var first = Reduced( source, MathF.Max( 1, block ) );
        using var second = mode == RedactionMode.Blur ? Reduced( first, MathF.Max( 1, secondary / primary ) ) : null;
        var result = second ?? first;
        canvas.DrawImage( result, SKRect.Create( -pad, -pad, source.Width, source.Height ),
            new SKSamplingOptions( mode == RedactionMode.Pixelate ? SKFilterMode.Nearest : SKFilterMode.Linear ) );

        if ( mode == RedactionMode.Blur )
        {
            using var tint = new SKPaint { Color = average.WithAlpha( ( byte ) MathF.Round( 255 * (.05f + .06f * MathF.Pow( normalized, .6f )) ) ) };
            canvas.DrawRect( SKRect.Create( width, height ), tint );
        }
    }

    private void PaintPixelBlocks( SKCanvas canvas, SKImage source, float block )
    {
        var step = Math.Max( 1, ( int ) MathF.Round( block, MidpointRounding.AwayFromZero ) );
        var width = Math.Max( 1, (source.Width + step - 1) / step );
        var height = Math.Max( 1, (source.Height + step - 1) / step );
        using var input = new SKBitmap( source.Width, source.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
        source.ReadPixels( input.Info, input.GetPixels( ), input.RowBytes, 0, 0 );
        using var small = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Opaque );
        var output = small.GetPixelSpan( );
        for ( var y = 0; y < height; y++ )
        {
            stop.ThrowIfCancellationRequested( );
            for ( var x = 0; x < width; x++ )
            {
                var region = new SKRectI( x * step, y * step, Math.Min( (x + 1) * step, source.Width ), Math.Min( (y + 1) * step, source.Height ) );
                var color = Average( input, region );
                var destination = y * small.RowBytes + x * 4;
                output[destination] = color.Blue;
                output[destination + 1] = color.Green;
                output[destination + 2] = color.Red;
                output[destination + 3] = 255;
            }
        }

        using var pixels = SKImage.FromBitmap( small );
        canvas.DrawImage( pixels, SKRect.Create( width * step, height * step ), new SKSamplingOptions( SKFilterMode.Nearest ) );
    }

    /// <summary>Lets go of the document the last paint sampled, as a frame or a snapshot ends.</summary>
    internal void EndPaint( )
    {
        Document = null;
        Below = 0;
    }

    internal void Trim( ) => _redactions.Trim( );

    /// <summary>Lets go of every processed redaction, as when the pixels below them change.</summary>
    internal void ForgetProcessed( )
    {
        _redactions.Dispose( );
        _redactionOrder.Clear( );
    }

    public void Dispose( ) => ForgetProcessed( );
}
