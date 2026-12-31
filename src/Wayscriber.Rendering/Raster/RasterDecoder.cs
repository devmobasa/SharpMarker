using SkiaSharp;
using Wayscriber.Domain;

namespace Wayscriber.Rendering;

/// <summary>A worker owns the codec and conversion surface; only bounded managed bytes leave it.</summary>
public static class RasterDecoder
{
    /// <summary>The size an encoded image decodes to, read from its header without decoding it; null for one that would not decode.</summary>
    public static (int Width, int Height)? Measure( ReadOnlyMemory<byte> encoded )
    {
        if ( encoded.Length < 4 || encoded.Length > 256 * 1024 * 1024 )
        {
            return null;
        }

        using var data = SKData.CreateCopy( encoded.Span );
        using var codec = SKCodec.Create( data );

        return Admitted( codec ) ? (codec!.Info.Width, codec.Info.Height) : null;
    }

    public static RasterPixels? Decode( ReadOnlyMemory<byte> encoded, CancellationToken stop )
    {
        stop.ThrowIfCancellationRequested( );
        if ( encoded.Length < 4 || encoded.Length > 256 * 1024 * 1024 )
        {
            return null;
        }

        using var data = SKData.CreateCopy( encoded.Span );
        using var codec = SKCodec.Create( data );
        if ( !Admitted( codec ) )
        {
            return null;
        }

        using var color = SKColorSpace.CreateSrgb( );
        var info = new SKImageInfo( codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul, color );
        using var decoded = new SKBitmap( info );
        if ( codec.GetPixels( info, decoded.GetPixels( ) ) != SKCodecResult.Success )
        {
            return null;
        }

        stop.ThrowIfCancellationRequested( );
        var origin = ( int ) codec.EncodedOrigin;
        if ( origin == 1 )
        {
            return new( decoded.Width, decoded.Height, decoded.Bytes );
        }

        var swapped = origin >= 5;
        var width = swapped ? decoded.Height : decoded.Width;
        var height = swapped ? decoded.Width : decoded.Height;
        using var upright = new SKBitmap( new SKImageInfo( width, height, SKColorType.Bgra8888, SKAlphaType.Premul, color ) );
        using var canvas = new SKCanvas( upright );
        canvas.Clear( SKColors.Transparent );
        canvas.SetMatrix( Orientation( origin, decoded.Width, decoded.Height ) );
        decoded.SetImmutable( );
        canvas.DrawBitmap( decoded, 0, 0, new SKSamplingOptions( SKFilterMode.Nearest ) );
        stop.ThrowIfCancellationRequested( );

        return new( width, height, upright.Bytes );
    }

    /// <summary>
    /// Decodes an admitted PNG or JPEG directly into an immutable <see cref="SKImage"/> without copying through a managed pixel array.
    /// Invokes <paramref name="reserve"/> with the decoded dimensions before allocating the pixel bitmap.
    /// </summary>
    internal static SKImage? DecodeImage( ReadOnlyMemory<byte> encoded, CancellationToken stop,
        Func<(int Width, int Height), IDisposable>? reserve = null )
    {
        stop.ThrowIfCancellationRequested( );
        if ( encoded.Length < 4 || encoded.Length > 256 * 1024 * 1024 )
        {
            return null;
        }

        using var data = SKData.CreateCopy( encoded.Span );
        using var codec = SKCodec.Create( data );
        if ( !Admitted( codec ) )
        {
            return null;
        }

        var width = codec!.Info.Width;
        var height = codec.Info.Height;
        using var reservation = reserve?.Invoke( (width, height) );
        using var color = SKColorSpace.CreateSrgb( );
        var decodeInfo = new SKImageInfo( width, height, SKColorType.Bgra8888, SKAlphaType.Premul, color );
        var bitmapInfo = new SKImageInfo( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        using var decoded = new SKBitmap( bitmapInfo );
        if ( codec.GetPixels( decodeInfo, decoded.GetPixels( ) ) != SKCodecResult.Success )
        {
            return null;
        }

        stop.ThrowIfCancellationRequested( );
        var origin = ( int ) codec.EncodedOrigin;
        if ( origin == 1 )
        {
            decoded.SetImmutable( );

            return SKImage.FromBitmap( decoded );
        }

        var swapped = origin >= 5;
        var uprightWidth = swapped ? decoded.Height : decoded.Width;
        var uprightHeight = swapped ? decoded.Width : decoded.Height;
        using var upright = new SKBitmap( new SKImageInfo( uprightWidth, uprightHeight, SKColorType.Bgra8888, SKAlphaType.Premul ) );
        using ( var canvas = new SKCanvas( upright ) )
        {
            canvas.Clear( SKColors.Transparent );
            canvas.SetMatrix( Orientation( origin, decoded.Width, decoded.Height ) );
            decoded.SetImmutable( );
            canvas.DrawBitmap( decoded, 0, 0, new SKSamplingOptions( SKFilterMode.Nearest ) );
        }

        stop.ThrowIfCancellationRequested( );
        upright.SetImmutable( );

        return SKImage.FromBitmap( upright );
    }

    /// <summary>A PNG or JPEG of at most 16384 pixels a side and 64 megapixels.</summary>
    private static bool Admitted( SKCodec? codec ) => codec is not null &&
                                                      codec.EncodedFormat is (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg) &&
                                                      codec.Info.Width is > 0 and <= 16384 &&
                                                      codec.Info.Height is > 0 and <= 16384 &&
                                                      ( long ) codec.Info.Width * codec.Info.Height <= 64L * 1024 * 1024;

    private static SKMatrix Orientation( int origin, int width, int height ) => origin switch
    {
        2 => new( -1, 0, width, 0, 1, 0,
            0, 0, 1 ),
        3 => new( -1, 0, width, 0, -1, height,
            0, 0, 1 ),
        4 => new( 1, 0, 0, 0, -1, height,
            0, 0, 1 ),
        5 => new( 0, 1, 0, 1, 0, 0,
            0, 0, 1 ),
        6 => new( 0, -1, height, 1, 0, 0,
            0, 0, 1 ),
        7 => new( 0, -1, height, -1, 0, width,
            0, 0, 1 ),
        8 => new( 0, 1, 0, -1, 0, width,
            0, 0, 1 ),
        _ => SKMatrix.Identity
    };
}
