using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using SkiaSharp;

namespace SharpMarker.TestSupport;

/// <summary>How <see cref="ScenePngBuilder.Image"/> stores pixels.</summary>
internal enum PngColor
{
    /// <summary>Colour type 2: opaque 8-bit RGB.</summary>
    Rgb,

    /// <summary>Colour type 6: 8-bit RGB with straight alpha.</summary>
    Rgba,
}

/// <summary>
/// Builds small valid PNGs of an exact length for scene image tests. Chunk CRCs come from zlib's gzip
/// trailer, independently of the application's CRC.
/// </summary>
internal static class ScenePngBuilder
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// A decodable 1×1 RGBA PNG of exactly <paramref name="length"/> bytes, padded with a <c>tEXt</c> chunk.
    /// Different <paramref name="variant"/> values give different bytes, so different asset identities.
    /// </summary>
    public static byte[] Padded( int length, int variant )
    {
        var pixel = Pixel( ( byte ) variant );
        var fixedPart = Signature.Length + (12 + 13) + 12 + (12 + pixel.Length) + 12;
        var padding = length - fixedPart;
        ArgumentOutOfRangeException.ThrowIfLessThan( padding, 8 );
        var text = new byte[padding];
        text
            .AsSpan( )
            .Fill( ( byte ) 'x' );

        Encoding
            .ASCII.GetBytes( $"v{variant:D6}" )
            .CopyTo( text, 0 );

        text[7] = 0;
        byte[] png = [.. Signature, .. Header( 1, 1 ), .. Chunk( "tEXt", text ), .. Chunk( "IDAT", pixel ), .. Chunk( "IEND", [] )];

        return png.Length == length ? png : throw new InvalidOperationException( "The padded PNG has the wrong length." );
    }

    /// <summary>
    /// An 8-bit PNG whose every pixel is <paramref name="pixel"/>(x, y), written here with zlib rather than by the
    /// renderer's encoder. <see cref="PngColor.Rgb"/> ignores alpha; <see cref="PngColor.Rgba"/> stores it straight.
    /// </summary>
    public static byte[] Image( int width, int height, PngColor color, Func<int, int, SKColor> pixel )
    {
        var channels = color == PngColor.Rgba ? 4 : 3;
        var stride = 1 + width * channels;
        var raw = new byte[stride * height];
        for ( var y = 0; y < height; y++ )
        {
            // Filter type 0 (None) keeps each row's bytes equal to its pixels.
            var row = y * stride + 1;
            for ( var x = 0; x < width; x++ )
            {
                var value = pixel( x, y );
                var offset = row + x * channels;
                raw[offset] = value.Red;
                raw[offset + 1] = value.Green;
                raw[offset + 2] = value.Blue;
                if ( channels == 4 )
                {
                    raw[offset + 3] = value.Alpha;
                }
            }
        }

        using var compressed = new MemoryStream( );
        using ( var zlib = new ZLibStream( compressed, CompressionLevel.Fastest, leaveOpen: true ) )
        {
            zlib.Write( raw );
        }

        return
        [
            .. Signature, .. Header( ( uint ) width, ( uint ) height, colorType: channels == 4 ? ( byte ) 6 : ( byte ) 2 ),
            .. Chunk( "IDAT", compressed.ToArray( ) ), .. Chunk( "IEND", [] )
        ];
    }

    /// <summary>A PNG whose chunk layout is valid but whose image data does not inflate.</summary>
    public static byte[] CorruptImageData( ) =>
        [.. Signature, .. Header( 1, 1 ), .. Chunk( "IDAT", [0x78, 0x01, 0xFF, 0xFF, 0xFF, 0xFF] ), .. Chunk( "IEND", [] )];

    public static byte[] Fixture( string file ) => File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "ImageScenes", file ) );

    private static byte[] Header( uint width, uint height, byte colorType = 6 )
    {
        var data = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian( data, width );
        BinaryPrimitives.WriteUInt32BigEndian( data.AsSpan( 4 ), height );
        data[8] = 8;
        data[9] = colorType;

        return Chunk( "IHDR", data );
    }

    private static byte[] Pixel( byte red )
    {
        using var buffer = new MemoryStream( );
        using ( var zlib = new ZLibStream( buffer, CompressionLevel.NoCompression, leaveOpen: true ) )
        {
            zlib.Write( [0, red, 0x40, 0x80, 0xFF] );
        }

        return buffer.ToArray( );
    }

    private static byte[] Chunk( string type, byte[] data )
    {
        byte[] typed = [.. Encoding.ASCII.GetBytes( type ), .. data];
        var chunk = new byte[12 + data.Length];
        BinaryPrimitives.WriteUInt32BigEndian( chunk, ( uint ) data.Length );
        typed.CopyTo( chunk, 4 );
        BinaryPrimitives.WriteUInt32BigEndian( chunk.AsSpan( 8 + data.Length ), Crc( typed ) );

        return chunk;
    }

    private static uint Crc( byte[] bytes )
    {
        using var buffer = new MemoryStream( );
        using ( var gzip = new GZipStream( buffer, CompressionLevel.Fastest, leaveOpen: true ) )
        {
            gzip.Write( bytes );
        }

        return BinaryPrimitives.ReadUInt32LittleEndian( buffer
            .ToArray( )
            .AsSpan( ( int ) buffer.Length - 8 ) );
    }
}
