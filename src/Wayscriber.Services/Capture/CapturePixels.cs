using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Capture;

namespace Wayscriber.Services.Capture;

/// <summary>Decode a complete desktop PNG, refuse size mismatches, and flatten its alpha on black.</summary>
public static class CapturePixels
{
    internal const int BytesPerPixel = 4;

    private const int JpegQuality = 95;

    /// <summary>Stands for a desktop's pixels while they are drawn; no picture has it, as an id is the digest of a file.</summary>
    internal static readonly AssetId Desktop = new( new string( '0', 64 ) );

    public static byte[]? Encode( byte[] bytes, string format, int? expectedWidth = null, int? expectedHeight = null ) =>
        format is not (TokenNames.Png or TokenNames.Jpg or TokenNames.Jpeg) || Decode( bytes, expectedWidth, expectedHeight ) is not { } raster
            ? null
            : Encode( raster, format );

    /// <summary>
    /// A complete desktop PNG as tightly packed BGRA, its alpha flattened on black; null when it is incomplete, not a PNG, over the 64-megapixel
    /// limit or not of the expected size.
    /// </summary>
    public static RasterPixels? Decode( byte[] bytes, int? expectedWidth = null, int? expectedHeight = null )
    {
        ReadOnlySpan<byte> end = [0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130];
        if ( bytes.Length < 33 ||
             !bytes
                 .AsSpan( bytes.Length - 12 )
                 .SequenceEqual( end ) )
        {
            return null;
        }

        using var data = SKData.CreateCopy( bytes );
        using var codec = SKCodec.Create( data );
        if ( codec is null ||
             codec.EncodedFormat != SKEncodedImageFormat.Png ||
             codec.Info.Width <= 0 ||
             codec.Info.Height <= 0 ||
             ( long ) codec.Info.Width * codec.Info.Height > 64L * 1024 * 1024 ||
             expectedWidth is { } width && codec.Info.Width != width ||
             expectedHeight is { } height && codec.Info.Height != height )
        {
            return null;
        }

        using var space = SKColorSpace.CreateSrgb( );
        using var decoded = new SKBitmap( new SKImageInfo( codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul, space ) );
        if ( codec.GetPixels( decoded.Info, decoded.GetPixels( ) ) != SKCodecResult.Success )
        {
            return null;
        }

        decoded.SetImmutable( );
        using var opaque = new SKBitmap( new SKImageInfo( decoded.Width, decoded.Height, SKColorType.Bgra8888, SKAlphaType.Opaque, space ) );
        using ( var canvas = new SKCanvas( opaque ) )
        {
            canvas.Clear( SKColors.Black );
            canvas.DrawBitmap( decoded, 0, 0, new SKSamplingOptions( SKFilterMode.Nearest ) );
        }

        return new( opaque.Width, opaque.Height, opaque
            .GetPixelSpan( )
            .ToArray( ) );
    }

    /// <summary>Encodes an opaque desktop raster as the PNG a capture would have produced.</summary>
    public static byte[]? Png( RasterPixels pixels ) => Encode( pixels, FormatNames.Png );

    /// <summary>
    /// Encodes a desktop raster as a screenshot in its configured format. PNG keeps alpha, so a gap between outputs stays transparent; JPEG
    /// has none, so a gap is black. The source stays alive and unchanged until synchronous encoding returns.
    /// </summary>
    public static byte[]? Encode( RasterPixels pixels, string format )
    {
        if ( format is not (TokenNames.Png or TokenNames.Jpg or TokenNames.Jpeg) ||
             pixels.Width <= 0 ||
             pixels.Height <= 0 ||
             pixels.Bgra.Length != ( long ) pixels.Width * pixels.Height * BytesPerPixel )
        {
            return null;
        }

        using var space = SKColorSpace.CreateSrgb( );
        var png = format == TokenNames.Png;
        var info = new SKImageInfo( pixels.Width, pixels.Height, SKColorType.Bgra8888, png ? SKAlphaType.Premul : SKAlphaType.Opaque, space );

        return EncodePixels( pixels, info, png );
    }

    private static byte[]? EncodePixels( RasterPixels pixels, SKImageInfo info, bool png )
    {
        using var image = SKImage.FromPixelCopy( info, pixels.Bgra.Span );
        using var copied = image.PeekPixels( );
        if ( copied is null )
        {
            return null;
        }

        return EncodePixmap( copied, png );
    }

    private static byte[]? EncodePixmap( SKPixmap pixmap, bool png )
    {
        using var encoded = png ? pixmap.Encode( ExportPixels.PngOptions ) : pixmap.Encode( new SKJpegEncoderOptions( JpegQuality ) );

        return encoded?.ToArray( );
    }

    /// <summary>
    /// The part of an output's native raster under a region given in global logical coordinates, or null when the region leaves the
    /// output. Edges round outwards, so a region that ends on a fractional native pixel keeps all of it.
    /// </summary>
    public static RasterPixels? Crop( RasterPixels pixels, CaptureGeometry output, Rect2 region ) =>
        PixelCrop.FromOutputRegion( output, region, pixels.Width, pixels.Height ) is { } crop ? Crop( pixels, crop ) : null;

    public static RasterPixels? Crop( RasterPixels pixels, PixelCrop crop )
    {
        var (left, top, right, bottom) = (crop.Left, crop.Top, crop.Right, crop.Bottom);
        if ( left < 0 || top < 0 || right > pixels.Width || bottom > pixels.Height || right <= left || bottom <= top )
        {
            return null;
        }

        var (width, height) = (right - left, bottom - top);
        var bytes = new byte[width * height * 4];
        for ( var row = 0; row < height; row++ )
        {
            pixels
                .Bgra.Span.Slice( ((top + row) * pixels.Width + left) * 4, width * 4 )
                .CopyTo( bytes.AsSpan( row * width * 4 ) );
        }

        return new( width, height, bytes );
    }

    /// <summary>
    /// A region across several outputs, at <paramref name="scale"/> native pixels per logical pixel: each output's part, read at its own
    /// scale and resampled linearly where scales differ. Later sources draw over earlier ones, so a caller lists the output that should win
    /// an overlap last. A gap no output covers stays transparent. Null when the result would exceed the 64-megapixel limit.
    /// </summary>
    public static RasterPixels? Stitch( Rect2 region, double scale, IReadOnlyList<(CaptureGeometry Output, RasterPixels Pixels)> sources )
    {
        const double Tolerance = 1e-9;
        var width = ( int ) Math.Ceiling( region.Width * scale - Tolerance );
        var height = ( int ) Math.Ceiling( region.Height * scale - Tolerance );
        if ( width <= 0 || height <= 0 || ( long ) width * height > 64L * 1024 * 1024 )
        {
            return null;
        }

        using var space = SKColorSpace.CreateSrgb( );
        var info = new SKImageInfo( width, height, SKColorType.Bgra8888, SKAlphaType.Premul, space );
        using var target = new SKBitmap( info );
        target.Erase( SKColors.Transparent );
        using ( var canvas = new SKCanvas( target ) )
        {
            foreach ( var (output, pixels) in sources )
            {
                if ( region.Intersect( new( output.X, output.Y, output.X + output.LogicalWidth, output.Y + output.LogicalHeight ) ) is not { } part ||
                     part.Width <= 0 ||
                     part.Height <= 0 ||
                     output.LogicalWidth <= 0 ||
                     output.LogicalHeight <= 0 )
                {
                    continue;
                }

                var sourceX = ( double ) pixels.Width / output.LogicalWidth;
                var sourceY = ( double ) pixels.Height / output.LogicalHeight;
                var from = new SKRect( ( float ) ((part.Left - output.X) * sourceX), ( float ) ((part.Top - output.Y) * sourceY),
                    ( float ) ((part.Right - output.X) * sourceX), ( float ) ((part.Bottom - output.Y) * sourceY) );

                var to = new SKRect( ( float ) ((part.Left - region.Left) * scale), ( float ) ((part.Top - region.Top) * scale),
                    ( float ) ((part.Right - region.Left) * scale), ( float ) ((part.Bottom - region.Top) * scale) );

                var same = Math.Abs( sourceX - scale ) < Tolerance && Math.Abs( sourceY - scale ) < Tolerance;
                using var source = SKImage.FromPixelCopy( new( pixels.Width, pixels.Height, SKColorType.Bgra8888, SKAlphaType.Premul, space ),
                    pixels.Bgra.Span );

                canvas.DrawImage( source, from, to, new SKSamplingOptions( same ? SKFilterMode.Nearest : SKFilterMode.Linear ), null );
            }
        }

        return new( width, height, target
            .GetPixelSpan( )
            .ToArray( ) );
    }
}
