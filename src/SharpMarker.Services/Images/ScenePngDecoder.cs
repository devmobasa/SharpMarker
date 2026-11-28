using SkiaSharp;

namespace SharpMarker.Services.Images;

/// <summary>The outcome of decoding a scene image.</summary>
internal abstract record ScenePngDecode
{
    private ScenePngDecode( )
    {
    }

    /// <summary>A complete, immutable raster. The receiver owns and disposes <paramref name = "Image"/>.</summary>
    internal sealed record Decoded( SKImage Image ) : ScenePngDecode;

    /// <summary>The bytes were refused before or during decoding; no raster is left allocated.</summary>
    internal sealed record Refused( PngRefusal Reason, string Detail ) : ScenePngDecode;
}

/// <summary>
/// Decodes an admitted PNG with the scene image policy: a 32-bit BGRA premultiplied raster in the sRGB
/// color space, at the encoded size, with no resampling and no orientation change.
/// </summary>
/// <remarks>
/// <para>
/// Color: an untagged image and an image with an <c>sRGB</c> chunk are taken as sRGB, so their
/// pixel values are unchanged. <c>iCCP</c>, <c>gAMA</c> and <c>cHRM</c> tags are honoured and
/// converted to sRGB by the codec; a <c>gAMA</c> of 1/2.2 therefore changes dark tones slightly
/// (it is a pure power curve, not the sRGB curve). The raster keeps an sRGB tag; drawing it onto the
/// application's untagged surfaces copies its values without further conversion.
/// </para>
/// <para>
/// Alpha is preserved and premultiplied. Native decoding cannot be interrupted, so this method has
/// no cancellation; callers run it on a worker and discard a late result.
/// </para>
/// </remarks>
internal static class ScenePngDecoder
{
    /// <summary>Inspects, then decodes <paramref name = "png"/>. A partial decode is refused, never returned.</summary>
    public static unsafe ScenePngDecode Decode( byte[] png )
    {
        ArgumentNullException.ThrowIfNull( png );
        var inspection = PngAdmission.Inspect( png );
        if ( inspection is PngInspection.Refused refused )
        {
            return new ScenePngDecode.Refused( refused.Reason, refused.Detail );
        }

        var size = (( PngInspection.Accepted ) inspection).Size;
        fixed ( byte* bytes = png )
        {
            return DecodeAdmitted( bytes, png.Length, size );
        }
    }

    /// <summary>Decodes pinned PNG bytes whose header size is <paramref name = "size"/>. The bytes stay pinned for the whole call.</summary>
    private static unsafe ScenePngDecode DecodeAdmitted( byte* bytes, int length, PixelSize size )
    {
        // Wraps the pinned bytes without copying; the codec and data are released before this method returns.
        using var data = SKData.Create( ( IntPtr ) bytes, length );
        using var codec = SKCodec.Create( data );
        if ( codec is null || codec.EncodedFormat != SKEncodedImageFormat.Png )
        {
            return new ScenePngDecode.Refused( PngRefusal.CorruptImageData, "The codec did not recognize the PNG." );
        }

        if ( new PixelSize( codec.Info.Width, codec.Info.Height ) != size )
        {
            return new ScenePngDecode.Refused( PngRefusal.InvalidHeader, $"The codec reports {codec.Info.Width}x{codec.Info.Height}, 'IHDR' {size}." );
        }

        using var space = SKColorSpace.CreateSrgb( );
        var info = new SKImageInfo( size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul, space );
        var bitmap = new SKBitmap( );
        try
        {
            if ( !bitmap.TryAllocPixels( info ) )
            {
                return new ScenePngDecode.Refused( PngRefusal.TooLarge, $"Could not allocate a {size} raster." );
            }

            var result = codec.GetPixels( info, bitmap.GetPixels( ) );
            if ( result != SKCodecResult.Success )
            {
                return new ScenePngDecode.Refused( PngRefusal.CorruptImageData, $"The codec returned {result}." );
            }

            // An immutable bitmap lends its pixels to the image instead of being copied.
            bitmap.SetImmutable( );
            var image = SKImage.FromBitmap( bitmap ) ?? throw new InvalidOperationException( "Could not wrap the decoded raster." );

            return new ScenePngDecode.Decoded( image );
        }
        finally
        {
            bitmap.Dispose( );
        }
    }
}
