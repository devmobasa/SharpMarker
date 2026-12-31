using SkiaSharp;
using Wayscriber.Domain;
using Wayscriber.Interaction.Capture;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Services.Capture;

/// <summary>Full PNG stays immutable; review carries a bounded preview and crops exact source pixels on a worker.</summary>
public static class ExportPixels
{
    /// <summary>The zlib compression level used for fast Sub-filtered PNG encoding.</summary>
    private const int PngCompressionLevel = 1;

    /// <summary>Fast lossless PNG encoding (Sub row filter, zlib level 1) shared across captures and exports.</summary>
    internal static readonly SKPngEncoderOptions PngOptions = new( SKPngEncoderFilterFlags.Sub, PngCompressionLevel );

    /// <summary>The widest preview a review shows, in pixels.</summary>
    private const double PreviewWidth = 1600;

    /// <summary>The tallest preview a review shows, in pixels.</summary>
    private const double PreviewHeight = 900;

    public static byte[] OverDesktop( RasterPixels desktop, ReadOnlyMemory<byte> png )
    {
        using var layer = Decode( png );
        if ( layer.Width != desktop.Width || layer.Height != desktop.Height || desktop.Bgra.Length != ( long ) desktop.Width * desktop.Height * 4 )
        {
            throw new ArgumentException( "The canvas and desktop must have the same pixel dimensions" );
        }

        using var target = new SKBitmap( layer.Info );
        desktop.Bgra.Span.CopyTo( target.GetPixelSpan( ) );
        using ( var canvas = new SKCanvas( target ) )
        {
            canvas.DrawBitmap( layer, 0, 0, new SKSamplingOptions( SKFilterMode.Nearest ) );
        }

        return EncodePng( target );
    }

    /// <summary>Encodes <paramref name="bitmap"/> as a fast lossless PNG without copying its pixels first.</summary>
    internal static byte[]? TryEncodePng( SKBitmap bitmap )
    {
        using var pixmap = bitmap.PeekPixels( );
        if ( pixmap is null )
        {
            return null;
        }

        using var encoded = pixmap.Encode( PngOptions );

        return encoded?.ToArray( );
    }

    /// <summary>Encodes <paramref name="bitmap"/> as a fast lossless PNG or throws when Skia refuses it.</summary>
    internal static byte[] EncodePng( SKBitmap bitmap )
    {
        var encoded = TryEncodePng( bitmap );
        if ( encoded is null )
        {
            throw new InvalidOperationException( "The bitmap could not be encoded as PNG" );
        }

        return encoded;
    }

    public static ReviewImage Prepare( byte[] png, WorkerNotice label )
    {
        using var decoded = Decode( png );

        return Prepare( png, decoded, label );
    }

    /// <summary>
    /// The export of <paramref name="png"/> for a direct delivery, which no review card shows: the PNG is decoded in full, as the review's
    /// preview once decoded it, so a damaged one is refused before it reaches a sink; no preview is made.
    /// </summary>
    internal static ReviewImage Delivery( byte[] png, WorkerNotice label )
    {
        using var decoded = Decode( png );

        return new( png, ReadOnlyMemory<byte>.Empty, decoded.Width, decoded.Height, label );
    }

    /// <summary>
    /// The review of <paramref name="png"/> from the premultiplied pixels it was encoded from. PNG keeps them exactly, so the preview is the one a
    /// decode of <paramref name="png"/> gives, without the decode. An image that already fits the preview bounds keeps its PNG as the preview.
    /// The review card decodes the PNG before every delivery, which refuses a damaged one.
    /// </summary>
    internal static ReviewImage Prepare( byte[] png, SKBitmap pixels, WorkerNotice label )
    {
        if ( pixels.Width <= PreviewWidth && pixels.Height <= PreviewHeight )
        {
            return new( png, png, pixels.Width, pixels.Height, label );
        }

        return new( png, Preview( pixels ), pixels.Width, pixels.Height, label );
    }

    /// <summary>Copies a pixel crop directly from a desktop raster into an sRGB premultiplied bitmap.</summary>
    internal static SKBitmap CropBitmap( RasterPixels source, PixelCrop crop )
    {
        if ( !IsInside( crop, source.Width, source.Height ) || source.Bgra.Length != ( long ) source.Width * source.Height * CapturePixels.BytesPerPixel )
        {
            throw new ArgumentException( "The crop could not be extracted" );
        }

        using var space = SKColorSpace.CreateSrgb( );
        var bitmap = new SKBitmap( new SKImageInfo( crop.Width, crop.Height, SKColorType.Bgra8888, SKAlphaType.Premul, space ) );
        var input = source.Bgra.Span;
        var output = bitmap.GetPixelSpan( );
        var rowBytes = crop.Width * CapturePixels.BytesPerPixel;
        for ( var row = 0; row < crop.Height; row++ )
        {
            input
                .Slice( ((crop.Top + row) * source.Width + crop.Left) * CapturePixels.BytesPerPixel, rowBytes )
                .CopyTo( output.Slice( row * bitmap.RowBytes, rowBytes ) );
        }

        return bitmap;
    }

    /// <summary>The pixels scaled to fit the preview's bounds, never up, as a PNG.</summary>
    private static byte[] Preview( SKBitmap source )
    {
        var scale = Math.Min( 1, Math.Min( PreviewWidth / source.Width, PreviewHeight / source.Height ) );
        var width = Math.Max( 1, ( int ) Math.Round( source.Width * scale ) );
        var height = Math.Max( 1, ( int ) Math.Round( source.Height * scale ) );
        using var preview = new SKBitmap( width, height, SKColorType.Bgra8888, SKAlphaType.Premul );
        using ( var canvas = new SKCanvas( preview ) )
        {
            canvas.Clear( SKColors.Transparent );
            canvas.DrawBitmap( source, SKRect.Create( width, height ), new SKSamplingOptions( SKFilterMode.Linear ) );
        }

        return EncodePng( preview );
    }

    /// <summary>The crop of a decoded image as a bitmap that shares its pixels, and may be painted on only when the image may.</summary>
    internal static SKBitmap Subset( SKBitmap decoded, PixelCrop crop )
    {
        if ( !IsInside( crop, decoded.Width, decoded.Height ) )
        {
            throw new ArgumentException( "The crop must contain at least one source pixel inside the image" );
        }

        var subset = new SKBitmap( );
        if ( !decoded.ExtractSubset( subset, new SKRectI( crop.Left, crop.Top, crop.Right, crop.Bottom ) ) )
        {
            subset.Dispose( );

            throw new ArgumentException( "The crop could not be extracted" );
        }

        return subset;
    }

    public static byte[] Crop( ReadOnlyMemory<byte> png, PixelCrop crop )
    {
        using var decoded = Decode( png );
        using var subset = Subset( decoded, crop );

        return EncodePng( subset );
    }

    /// <summary>Whether the crop holds at least one pixel and lies inside an image of this size.</summary>
    private static bool IsInside( PixelCrop crop, int width, int height ) =>
        crop is { Left: >= 0, Top: >= 0, Width: > 0, Height: > 0 } && crop.Right <= width && crop.Bottom <= height;

    internal static SKBitmap Decode( ReadOnlyMemory<byte> png, bool immutable = true )
    {
        ReadOnlySpan<byte> end = [0, 0, 0, 0, 73, 69, 78, 68, 174, 66, 96, 130];
        if ( png.Length < 33 ||
             !png
                 .Span[^12..]
                 .SequenceEqual( end ) )
        {
            throw new ArgumentException( "Export PNG is incomplete" );
        }

        using var data = SKData.CreateCopy( png.Span );
        using var codec = SKCodec.Create( data );
        if ( codec is null ||
             codec.EncodedFormat != SKEncodedImageFormat.Png ||
             codec.Info.Width <= 0 ||
             codec.Info.Height <= 0 ||
             ( long ) codec.Info.Width * codec.Info.Height > 64L * 1024 * 1024 )
        {
            throw new ArgumentException( "Invalid export PNG dimensions" );
        }

        using var space = SKColorSpace.CreateSrgb( );
        var bitmap = new SKBitmap( new SKImageInfo( codec.Info.Width, codec.Info.Height, SKColorType.Bgra8888, SKAlphaType.Premul, space ) );
        if ( codec.GetPixels( bitmap.Info, bitmap.GetPixels( ) ) != SKCodecResult.Success )
        {
            bitmap.Dispose( );

            throw new ArgumentException( "Export PNG did not decode completely" );
        }

        if ( immutable )
        {
            bitmap.SetImmutable( );
        }

        return bitmap;
    }
}
