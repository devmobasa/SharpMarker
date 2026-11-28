using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering;

/// <summary>
/// The images of one PDF. Each asset is decoded once and each piece cut from it is made once, so a picture several pages share goes into
/// the file once; an image is let go after the last page that shows it, and decoded pixels kept at once stay under a budget. Only what a
/// page shows goes in: a PDF keeps every pixel an image holds, clipped or not, so a crop keeps only its crop and the part of an image
/// beyond the page is cut away, but for one texel at the cut that the viewer's filter samples at the page's edge.
/// </summary>
/// <param name="budget">The most decoded bytes kept at once; an export that needs more is refused rather than run out of memory.</param>
internal sealed class PdfImages( Func<AssetId, ReadOnlyMemory<byte>?> assets, CancellationToken stop, long budget = PdfImages.DefaultBudget ) : IDisposable
{
    /// <summary>A gigabyte of decoded pixels: about 260 megapixels at once.</summary>
    internal const long DefaultBudget = 1L << 30;

    /// <summary>The copies of an image's pixels its decoding holds at once at most.</summary>
    private const int DecodeCopies = 3;

    /// <summary>How close to a whole texel an edge counts as on it, so float error never rounds a crop outwards.</summary>
    private const double Snap = 1e-3;

    private readonly Dictionary<AssetId, SKImage?> _decoded = [];

    private readonly Dictionary<(uint Image, SKRectI Part), SKImage> _pieces = [];

    private long _bytes;

    /// <summary>The page being drawn, in device units; what falls outside it is not embedded.</summary>
    internal SKRect Page { get; set; }

    /// <summary>An asset's image, decoded the first time a page asks for it; null when its bytes are missing or unreadable.</summary>
    /// <exception cref="InvalidOperationException">The decoded images would pass the budget.</exception>
    internal SKImage? Decoded( AssetId asset )
    {
        if ( _decoded.TryGetValue( asset, out var image ) )
        {
            return image;
        }

        image = null;
        if ( assets( asset ) is { } bytes && RasterDecoder.Measure( bytes ) is { } size )
        {
            // Decoding holds up to three copies at once, the codec's, a turned one and the one handed over, and converting two of them: the
            // budget admits them before any is made, and only the image kept stays charged.
            var kept = ( long ) size.Width * size.Height * 4;
            using ( Reserve( kept * DecodeCopies ) )
            {
                if ( RasterDecoder.Decode( bytes, stop ) is { } upright )
                {
                    using var pixels = new SKBitmap( upright.Width, upright.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
                    upright.Bgra.Span.CopyTo( pixels.GetPixelSpan( ) );
                    pixels.SetImmutable( );
                    image = SKImage.FromBitmap( pixels );
                }
            }

            if ( image is not null )
            {
                Charge( kept );
            }
        }

        _decoded[asset] = image;

        return image;
    }

    /// <summary>Lets go of assets no later page shows, with the pieces cut from them; the PDF keeps what it already holds of them.</summary>
    internal void Retire( IEnumerable<AssetId> done )
    {
        foreach ( var asset in done )
        {
            if ( !_decoded.Remove( asset, out var image ) || image is null )
            {
                continue;
            }

            foreach ( var key in _pieces
                         .Keys.Where( key => key.Image == image.UniqueId )
                         .ToArray( ) )
            {
                _pieces.Remove( key, out var piece );
                _bytes -= ( long ) piece!.Width * piece.Height * 4;
                piece.Dispose( );
            }

            _bytes -= ( long ) image.Width * image.Height * 4;
            image.Dispose( );
        }
    }

    /// <summary>Draws only the pixels shown on the page and holds the serialization copy against the budget while Skia writes them.</summary>
    internal void Draw( SKCanvas canvas, SKImage image, SKRect source, SKRect destination, SKPaint paint )
    {
        if ( Visible( image, source, destination, canvas.TotalMatrix ) is not { } piece )
        {
            return;
        }

        using var writing = Reserve( ( long ) piece.Image.Width * piece.Image.Height * 4 );
        using var shown = new CanvasScope( canvas );
        canvas.ClipRect( piece.Clip, antialias: paint.IsAntialias );
        ShapePainter.PaintDecodedImage( canvas, piece.Image, piece.Source, piece.Destination, paint );
    }

    /// <summary>
    /// What to draw for <paramref name="source"/> of <paramref name="image"/> into <paramref name="destination"/> under
    /// <paramref name="matrix"/>: a piece of the image holding that source and, for an upright draw, only what lands on the page. The piece
    /// is drawn whole, its texels where they fall, and clipped to what the source shows: a source within the piece would have the PDF
    /// backend cut it again to whole texels, dropping the one kept for the filter. Null when none of it lands on the page. A rotated draw
    /// keeps its whole source; a page with a rotated image reaching past it is drawn as a picture instead.
    /// </summary>
    internal (SKImage Image, SKRect Source, SKRect Destination, SKRect Clip)? Visible( SKImage image, SKRect source, SKRect destination, SKMatrix matrix )
    {
        if ( VisibleArea( source, destination, matrix, Page, new( image.Width, image.Height ) ) is not { } area )
        {
            return null;
        }

        var part = area.Pixels;
        if ( part == new SKRectI( 0, 0, image.Width, image.Height ) )
        {
            return (image, SKRect.Create( image.Width, image.Height ), area.Destination, area.Clip);
        }

        if ( !_pieces.TryGetValue( (image.UniqueId, part), out var piece ) )
        {
            // A copy of the pixels, not a view into the image: the file gets the piece and nothing around it.
            Charge( ( long ) part.Width * part.Height * 4 );
            using var pixels = new SKBitmap( part.Width, part.Height, SKColorType.Bgra8888, SKAlphaType.Premul );
            image.ReadPixels( pixels.Info, pixels.GetPixels( ), pixels.RowBytes, part.Left, part.Top );
            pixels.SetImmutable( );
            piece = SKImage.FromBitmap( pixels );
            _pieces[(image.UniqueId, part)] = piece;
        }

        return (piece, SKRect.Create( part.Width, part.Height ), area.Destination, area.Clip);
    }

    /// <summary>The visible source texels, where they land and their exact clip, calculated without allocating pixels.</summary>
    private static (SKRectI Pixels, SKRect Destination, SKRect Clip)? VisibleArea( SKRect source, SKRect destination, SKMatrix matrix, SKRect page,
        SKSizeI size )
    {
        // In double, and an edge the page does not cut keeps its source edge exactly, so no rounding reaches past the crop.
        var (left, top, right, bottom) = (( double ) source.Left, ( double ) source.Top, ( double ) source.Right, ( double ) source.Bottom);
        var (cutLeft, cutTop, cutRight, cutBottom) = (false, false, false, false);
        var upright = matrix is { SkewX: 0, SkewY: 0, ScaleX: > 0, ScaleY: > 0 };
        if ( upright && destination is { Width: > 0, Height: > 0 } )
        {
            var mapped = matrix.MapRect( destination );
            var on = SKRect.Intersect( mapped, page );
            if ( on.IsEmpty )
            {
                return null;
            }

            var (across, down) = (source.Width / ( double ) mapped.Width, source.Height / ( double ) mapped.Height);
            (cutLeft, cutTop, cutRight, cutBottom) = (on.Left > mapped.Left, on.Top > mapped.Top, on.Right < mapped.Right, on.Bottom < mapped.Bottom);
            left = cutLeft ? source.Left + (on.Left - mapped.Left) * across : left;
            top = cutTop ? source.Top + (on.Top - mapped.Top) * down : top;
            right = cutRight ? source.Left + (on.Right - mapped.Left) * across : right;
            bottom = cutBottom ? source.Top + (on.Bottom - mapped.Top) * down : bottom;
        }

        // Whole texels within the crop: a crop edge stays on the crop; a page cut keeps one texel beyond it for the viewer's filter.
        var crop = new SKRectI( Floor( source.Left ), Floor( source.Top ), Ceiling( source.Right ), Ceiling( source.Bottom ) );
        var part = SKRectI.Intersect(
            SKRectI.Intersect(
                new( Floor( left ) - (cutLeft ? 1 : 0), Floor( top ) - (cutTop ? 1 : 0), Ceiling( right ) + (cutRight ? 1 : 0),
                    Ceiling( bottom ) + (cutBottom ? 1 : 0) ), crop ), new( 0, 0, size.Width, size.Height ) );

        if ( part.IsEmpty )
        {
            return null;
        }

        var drawn = Placed( source, destination, left, top, right, bottom );
        var placed = Placed( source, destination, part.Left, part.Top, part.Right, part.Bottom );

        return (part, placed, drawn);
    }

    /// <summary>Where the texels from <paramref name="left"/> to <paramref name="right"/> of a source drawn into a destination land.</summary>
    private static SKRect Placed( SKRect source, SKRect destination, double left, double top, double right, double bottom ) => new(
        ( float ) (destination.Left + (left - source.Left) * destination.Width / source.Width),
        ( float ) (destination.Top + (top - source.Top) * destination.Height / source.Height),
        ( float ) (destination.Left + (right - source.Left) * destination.Width / source.Width),
        ( float ) (destination.Top + (bottom - source.Top) * destination.Height / source.Height) );

    /// <summary>Bytes the budget still allows.</summary>
    internal long Available => budget - _bytes;

    /// <summary>Holds <paramref name="bytes"/> of the budget until disposed, for pixels that live a while, such as a picture page's rasters.</summary>
    /// <exception cref="InvalidOperationException">They would pass the budget.</exception>
    internal Reservation Reserve( long bytes )
    {
        Charge( bytes );

        return new( this, bytes );
    }

    internal readonly struct Reservation( PdfImages owner, long bytes ) : IDisposable
    {
        public void Dispose( ) => owner._bytes -= bytes;
    }

    private void Charge( long bytes )
    {
        if ( _bytes + bytes > budget )
        {
            throw new InvalidOperationException( "the images of these scenes need more memory at once than an export may use; export fewer scenes" );
        }

        _bytes += bytes;
    }

    private static int Floor( double value ) => ( int ) Math.Floor( Math.Abs( value - Math.Round( value ) ) < Snap ? Math.Round( value ) : value );

    private static int Ceiling( double value ) => ( int ) Math.Ceiling( Math.Abs( value - Math.Round( value ) ) < Snap ? Math.Round( value ) : value );

    public void Dispose( )
    {
        foreach ( var image in _decoded.Values )
        {
            image?.Dispose( );
        }

        foreach ( var piece in _pieces.Values )
        {
            piece.Dispose( );
        }
    }
}
