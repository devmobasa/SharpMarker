using SkiaSharp;

namespace SharpMarker.Proofs;

/// <summary>
/// The image checks proofs make on screenshots and exports: exact pixel comparison, crops and samples, always on unpremultiplied
/// RGBA so a transparent pixel compares by its colour as well as its alpha.
/// </summary>
internal static class Png
{
    /// <summary>
    /// Decodes straight into unpremultiplied RGBA. Decoding to the default premultiplied format first would round translucent
    /// colours, so two different files could compare equal.
    /// </summary>
    public static SKBitmap Load( string path )
    {
        using var codec = SKCodec.Create( path ) ?? throw new InvalidDataException( "Not an image: " + path );
        var info = new SKImageInfo( codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul );

        return SKBitmap.Decode( codec, info ) ?? throw new InvalidDataException( "Could not decode as RGBA: " + path );
    }

    /// <summary>Counts pixels unlike the expected RGBA colour, clipped to the image.</summary>
    public static int CountNotColor( SKBitmap image, SKRectI area, SKColor expected )
    {
        var marked = 0;
        for ( var y = Math.Max( 0, area.Top ); y < Math.Min( image.Height, area.Bottom ); y++ )
        {
            for ( var x = Math.Max( 0, area.Left ); x < Math.Min( image.Width, area.Right ); x++ )
            {
                marked += image.GetPixel( x, y ) == expected ? 0 : 1;
            }
        }

        return marked;
    }

    /// <summary>The smallest rectangle holding every pixel that differs in any channel, or null when the images are equal.</summary>
    public static SKRectI? DifferenceBounds( SKBitmap first, SKBitmap second )
    {
        if ( first.Width != second.Width || first.Height != second.Height )
        {
            throw new ProofFailure( $"Images differ in size: {first.Width}x{first.Height} and {second.Width}x{second.Height}" );
        }

        int left = int.MaxValue, top = int.MaxValue, right = -1, bottom = -1;
        var a = first.GetPixelSpan( );
        var b = second.GetPixelSpan( );
        for ( var y = 0; y < first.Height; y++ )
        {
            var row = y * first.RowBytes;
            for ( var x = 0; x < first.Width; x++ )
            {
                var offset = row + x * 4;
                if ( a
                    .Slice( offset, 4 )
                    .SequenceEqual( b.Slice( offset, 4 ) ) )
                {
                    continue;
                }

                left = Math.Min( left, x );
                top = Math.Min( top, y );
                right = Math.Max( right, x + 1 );
                bottom = Math.Max( bottom, y + 1 );
            }
        }

        return right < 0 ? null : new SKRectI( left, top, right, bottom );
    }

    /// <summary>Writes the per-channel absolute difference of two equally sized images, opaque so it can be looked at.</summary>
    public static void SaveDifference( SKBitmap first, SKBitmap second, string path )
    {
        using var difference = new SKBitmap( first.Width, first.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul );
        var a = first.GetPixelSpan( );
        var b = second.GetPixelSpan( );
        var output = difference.GetPixelSpan( );
        for ( var index = 0; index < output.Length; index++ )
        {
            output[index] = index % 4 == 3 ? ( byte ) 255 : ( byte ) Math.Abs( a[index] - b[index] );
        }

        Save( difference, path );
    }

    /// <summary>The largest per-channel difference inside a rectangle, and the mean difference over the whole image.</summary>
    public static (int Maximum, double Mean) Difference( SKBitmap first, SKBitmap second, SKRectI? region = null )
    {
        var box = region ?? new SKRectI( 0, 0, first.Width, first.Height );
        var a = first.GetPixelSpan( );
        var b = second.GetPixelSpan( );
        var maximum = 0;
        double sum = 0;
        for ( var y = box.Top; y < box.Bottom; y++ )
        {
            for ( var x = box.Left; x < box.Right; x++ )
            {
                for ( var channel = 0; channel < 4; channel++ )
                {
                    var offset = y * first.RowBytes + x * 4 + channel;
                    var delta = Math.Abs( a[offset] - b[offset] );
                    maximum = Math.Max( maximum, delta );
                    sum += delta;
                }
            }
        }

        return (maximum, sum / Math.Max( 1, ( double ) box.Width * box.Height * 4 ));
    }

    public static SKBitmap Crop( SKBitmap source, SKRectI box )
    {
        var crop = new SKBitmap( box.Width, box.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul );
        if ( !source.ExtractSubset( crop, box ) )
        {
            throw new ProofFailure( "Crop is outside the image: " + box );
        }

        return crop.Copy( );
    }

    /// <summary>The pixel's red, green, blue and alpha.</summary>
    public static (byte R, byte G, byte B, byte A) Pixel( SKBitmap image, int x, int y )
    {
        var offset = y * image.RowBytes + x * 4;
        var span = image.GetPixelSpan( );

        return (span[offset], span[offset + 1], span[offset + 2], span[offset + 3]);
    }

    /// <summary>How many distinct RGBA values the image holds.</summary>
    public static int Colors( SKBitmap image )
    {
        var span = image.GetPixelSpan( );
        var colors = new HashSet<uint>( );
        for ( var y = 0; y < image.Height; y++ )
        {
            for ( var x = 0; x < image.Width; x++ )
            {
                colors.Add( BitConverter.ToUInt32( span.Slice( y * image.RowBytes + x * 4, 4 ) ) );
            }
        }

        return colors.Count;
    }

    public static void Save( SKBitmap image, string path )
    {
        using var data = image.Encode( SKEncodedImageFormat.Png, 100 ) ?? throw new IOException( "Could not encode " + path );
        using var file = File.Create( path );
        data.SaveTo( file );
    }

    /// <summary>Writes an image of one colour, such as a test PNG to import.</summary>
    public static void SaveSolid( string path, int width, int height, SKColor color )
    {
        using var image = new SKBitmap( width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul );
        image.Erase( color );
        Save( image, path );
    }

    public static string Hex( (byte R, byte G, byte B, byte A) pixel ) => $"#{pixel.R:X2}{pixel.G:X2}{pixel.B:X2}";

    /// <summary>Writes a checkerboard of square cells, starting with <paramref name="even"/> at the top left.</summary>
    public static void SaveChecker( string path, int width, int height, int cell, SKColor even, SKColor odd )
    {
        using var image = new SKBitmap( width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul );
        for ( var y = 0; y < height; y++ )
        {
            for ( var x = 0; x < width; x++ )
            {
                image.SetPixel( x, y, (x / cell + y / cell) % 2 == 0 ? even : odd );
            }
        }

        Save( image, path );
    }

    /// <summary>Whether every pixel has full alpha.</summary>
    public static bool Opaque( SKBitmap image )
    {
        var span = image.GetPixelSpan( );
        for ( var y = 0; y < image.Height; y++ )
        {
            for ( var x = 0; x < image.Width; x++ )
            {
                if ( span[y * image.RowBytes + x * 4 + 3] != 255 )
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>Whether any pixel differs in red, green or blue; alpha is ignored, as when comparing RGB conversions.</summary>
    public static bool ColorDiffers( SKBitmap first, SKBitmap second )
    {
        if ( first.Width != second.Width || first.Height != second.Height )
        {
            throw new ProofFailure( $"Images differ in size: {first.Width}x{first.Height} and {second.Width}x{second.Height}" );
        }

        var a = first.GetPixelSpan( );
        var b = second.GetPixelSpan( );
        for ( var y = 0; y < first.Height; y++ )
        {
            for ( var x = 0; x < first.Width; x++ )
            {
                var offset = y * first.RowBytes + x * 4;
                if ( !a
                        .Slice( offset, 3 )
                        .SequenceEqual( b.Slice( offset, 3 ) ) )
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The pixels as tightly packed BGRA rows, the byte order of a little-endian ARGB8888 Wayland buffer.</summary>
    public static byte[] Bgra( SKBitmap image )
    {
        var span = image.GetPixelSpan( );
        var raw = new byte[image.Width * image.Height * 4];
        for ( var y = 0; y < image.Height; y++ )
        {
            for ( var x = 0; x < image.Width; x++ )
            {
                var source = y * image.RowBytes + x * 4;
                var target = (y * image.Width + x) * 4;
                raw[target] = span[source + 2];
                raw[target + 1] = span[source + 1];
                raw[target + 2] = span[source];
                raw[target + 3] = span[source + 3];
            }
        }

        return raw;
    }
}
