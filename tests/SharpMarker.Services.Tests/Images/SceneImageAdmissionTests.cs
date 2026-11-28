using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using SharpMarker.Services.Images;
using SkiaSharp;

namespace SharpMarker.Services.Tests;

/// <summary>
/// PNG admission and decode policy for scene images. Committed fixtures come from
/// tools/fixtures/image-scene-pngs.py; other inputs are built here with CRCs taken from
/// zlib's gzip trailer, independently of the CRC under test.
/// </summary>
public sealed class SceneImageAdmissionTests
{
    [Theory]
    [InlineData( "opaque-grid.png", 64, 36 )]
    [InlineData( "alpha-grid.png", 32, 32 )]
    [InlineData( "portrait-grid.png", 24, 40 )]
    [InlineData( "tagged-srgb.png", 64, 36 )]
    public void FixtureMetadataIsAcceptedWithItsHeaderSize( string file, int width, int height )
    {
        var accepted = Assert.IsType<PngInspection.Accepted>( PngAdmission.Inspect( Fixture( file ) ) );
        Assert.Equal( new PixelSize( width, height ), accepted.Size );
    }

    [Theory]
    [InlineData( "animated.png", nameof( PngRefusal.Animated ) )]
    [InlineData( "exif-orientation-6.png", nameof( PngRefusal.UnsupportedOrientation ) )]
    [InlineData( "truncated.png", nameof( PngRefusal.Truncated ) )]
    public void AnimatedRotatedAndTruncatedFixturesAreRefused( string file, string reason ) => Assert.Equal( Enum.Parse<PngRefusal>( reason ),
        Assert.IsType<PngInspection.Refused>( PngAdmission.Inspect( Fixture( file ) ) )
            .Reason );

    [Fact]
    public void SignatureAndSizeAreCheckedFirst( )
    {
        Assert.Equal( PngRefusal.Empty, Refusal( [] ) );
        Assert.Equal( PngRefusal.NotPng, Refusal( Fixture( "opaque-grid.png" )[..7] ) );
        Assert.Equal( PngRefusal.NotPng, Refusal( Encoding.ASCII.GetBytes( "GIF89a......" ) ) );
        Assert.Equal( PngRefusal.TooManyBytes, Refusal( new byte[SceneImageLimits.MaximumEncodedBytes + 1] ) );
    }

    [Fact]
    public void AnImageOfExactlyTheByteLimitIsAccepted( )
    {
        var png = Png( Header( 1, 1 ), Chunk( "tEXt", [] ), Pixel( ) );
        var padding = SceneImageLimits.MaximumEncodedBytes - png.Length;
        var padded = Png( Header( 1, 1 ), Chunk( "tEXt", new byte[padding] ), Pixel( ) );

        Assert.Equal( SceneImageLimits.MaximumEncodedBytes, padded.Length );
        Assert.IsType<PngInspection.Accepted>( PngAdmission.Inspect( padded ) );
        Assert.Equal( PngRefusal.TooManyBytes, Refusal( [.. padded, 0] ) );
    }

    [Fact]
    public void ChunkLayoutErrorsAreRefused( )
    {
        var valid = Png( Header( 2, 2 ), Chunk( "tEXt", "Comment\0ok"u8.ToArray( ) ), Pixel( ) );
        Assert.IsType<PngInspection.Accepted>( PngAdmission.Inspect( valid ) );

        var badHeaderCrc = valid.ToArray( );
        badHeaderCrc[8 + 8 + 13] ^= 1;
        Assert.Equal( PngRefusal.CorruptChunk, Refusal( badHeaderCrc ) );

        var textOffset = 8 + 25;
        var badTextCrc = valid.ToArray( );
        badTextCrc[textOffset + 8] ^= 0x20;
        Assert.Equal( PngRefusal.CorruptChunk, Refusal( badTextCrc ) );

        var longText = valid.ToArray( );
        BinaryPrimitives.WriteUInt32BigEndian( longText.AsSpan( textOffset ), 0x7000_0000 );
        Assert.Equal( PngRefusal.Truncated, Refusal( longText ) );

        var impossibleLength = valid.ToArray( );
        BinaryPrimitives.WriteUInt32BigEndian( impossibleLength.AsSpan( textOffset ), 0x8000_0000 );
        Assert.Equal( PngRefusal.CorruptChunk, Refusal( impossibleLength ) );

        Assert.Equal( PngRefusal.CorruptChunk, Refusal( Png( Header( 2, 2 ), Chunk( "tE1t", [] ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.Truncated, Refusal( valid[..(textOffset + 5)] ) );
        Assert.Equal( PngRefusal.Truncated, Refusal( Png( Header( 2, 2 ) ) ) );
    }

    [Fact]
    public void HeaderMustComeFirstOnceAndDescribeAValidImage( )
    {
        Assert.Equal( PngRefusal.InvalidHeader, Refusal( Png( Chunk( "tEXt", [] ), Header( 2, 2 ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.InvalidHeader, Refusal( Png( Chunk( "CgBI", [0, 0, 0, 0] ), Header( 2, 2 ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.InvalidHeader, Refusal( Png( Header( 2, 2 ), Header( 2, 2 ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.InvalidHeader, Refusal( Png( Chunk( "IHDR", Header( 2, 2 )[8..20] ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.InvalidHeader, Refusal( Png( Header( 0, 2 ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.InvalidHeader, Refusal( Png( Header( 2, 0 ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.InvalidHeader, Refusal( Png( Header( 2, 2, bitDepth: 3 ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.InvalidHeader, Refusal( Png( Header( 2, 2, colorType: 5 ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.InvalidHeader, Refusal( Png( Header( 2, 2, colorType: 3, bitDepth: 16 ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.InvalidHeader, Refusal( Png( Header( 2, 2, interlace: 2 ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.InvalidHeader, Refusal( Png( Header( 0x8000_0000, 1 ), Pixel( ) ) ) );
    }

    [Theory]
    [InlineData( 16_384u, 976u, true )]
    [InlineData( 4_000u, 4_000u, true )]
    [InlineData( 976u, 16_384u, true )]
    [InlineData( 16_385u, 1u, false )]
    [InlineData( 1u, 16_385u, false )]
    [InlineData( 4_001u, 4_000u, false )]
    [InlineData( 16_384u, 16_384u, false )]
    [InlineData( 0x7FFF_FFFFu, 0x7FFF_FFFFu, false )]
    public void DimensionsAreBoundedPerAxisAndByArea( uint width, uint height, bool accepted )
    {
        var inspection = PngAdmission.Inspect( Png( Header( width, height ), Pixel( ) ) );
        if ( accepted )
        {
            Assert.Equal( new PixelSize( ( int ) width, ( int ) height ), Assert.IsType<PngInspection.Accepted>( inspection )
                .Size );
        }
        else
        {
            Assert.Equal( PngRefusal.TooLarge, Assert.IsType<PngInspection.Refused>( inspection )
                .Reason );
        }
    }

    [Fact]
    public void AnimationControlBeforeImageDataIsRefusedAndIgnoredAfterIt( )
    {
        var animation = Chunk( "acTL", [0, 0, 0, 2, 0, 0, 0, 0] );
        Assert.Equal( PngRefusal.Animated, Refusal( Png( Header( 2, 2 ), Chunk( "tEXt", [] ), animation, Pixel( ) ) ) );
        Assert.IsType<PngInspection.Accepted>( PngAdmission.Inspect( Png( Header( 2, 2 ), Pixel( ), animation, Chunk( "IEND", [] ) ) ) );
    }

    [Theory]
    [InlineData( true, 1, true )]
    [InlineData( false, 1, true )]
    [InlineData( true, 6, false )]
    [InlineData( false, 6, false )]
    [InlineData( false, 3, false )]
    [InlineData( true, 8, false )]
    public void OnlyUprightExifOrientationIsAccepted( bool bigEndian, ushort orientation, bool accepted )
    {
        var inspection = PngAdmission.Inspect( Png( Header( 2, 2 ), Chunk( "eXIf", Exif( bigEndian, (0x0112, 3, 1, orientation) ) ), Pixel( ) ) );
        if ( accepted )
        {
            Assert.IsType<PngInspection.Accepted>( inspection );
        }
        else
        {
            Assert.Equal( PngRefusal.UnsupportedOrientation, Assert.IsType<PngInspection.Refused>( inspection )
                .Reason );
        }
    }

    [Fact]
    public void ExifWithoutOrientationIsUprightAndUnreadableExifIsRefused( )
    {
        Assert.IsType<PngInspection.Accepted>( PngAdmission.Inspect( Png( Header( 2, 2 ), Chunk( "eXIf", Exif( true, (0x010F, 2, 1, 0) ) ), Pixel( ) ) ) );
        Assert.IsType<PngInspection.Accepted>( PngAdmission.Inspect( Png( Header( 2, 2 ), Chunk( "eXIf", Exif( false ) ), Pixel( ) ) ) );

        Assert.Equal( PngRefusal.UnsupportedOrientation, Refusal( Png( Header( 2, 2 ), Chunk( "eXIf", "Exif\0\0MM"u8.ToArray( ) ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.UnsupportedOrientation, Refusal( Png( Header( 2, 2 ), Chunk( "eXIf", Exif( true, (0x0112, 4, 1, 1) ) ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.UnsupportedOrientation, Refusal( Png( Header( 2, 2 ), Chunk( "eXIf", Exif( true, (0x0112, 3, 2, 1) ) ), Pixel( ) ) ) );
        var outside = Exif( true, (0x0112, 3, 1, 1) );
        BinaryPrimitives.WriteUInt32BigEndian( outside.AsSpan( 4 ), 400 );
        Assert.Equal( PngRefusal.UnsupportedOrientation, Refusal( Png( Header( 2, 2 ), Chunk( "eXIf", outside ), Pixel( ) ) ) );
        var tooManyEntries = Exif( false, (0x0112, 3, 1, 1) );
        BinaryPrimitives.WriteUInt16LittleEndian( tooManyEntries.AsSpan( 8 ), 5 );
        Assert.Equal( PngRefusal.UnsupportedOrientation, Refusal( Png( Header( 2, 2 ), Chunk( "eXIf", tooManyEntries ), Pixel( ) ) ) );
    }

    [Fact]
    public void UnknownAncillaryChunksAreIgnoredAndUnknownCriticalChunksRefused( )
    {
        Assert.IsType<PngInspection.Accepted>( PngAdmission.Inspect( Png( Header( 2, 2 ), Chunk( "vpAg", [1, 2, 3] ), Chunk( "zzZz", [] ),
            Chunk( "PLTE", [0, 0, 0] ), Pixel( ) ) ) );

        Assert.Equal( PngRefusal.UnsupportedCriticalChunk, Refusal( Png( Header( 2, 2 ), Chunk( "ABCD", [] ), Pixel( ) ) ) );
        Assert.Equal( PngRefusal.NoImageData, Refusal( Png( Header( 2, 2 ), Chunk( "IEND", [] ) ) ) );
    }

    [Fact]
    public void CrcMatchesTheStandardCheckValue( )
    {
        Assert.Equal( 0xCBF43926u, PngCrc.Compute( "123456789"u8 ) );
        Assert.Equal( 0xAE426082u, PngCrc.Compute( "IEND"u8 ) );
    }

    [Fact]
    public void OpaqueFixtureDecodesToItsSpecifiedPixels( )
    {
        using var image = Decoded( "opaque-grid.png" );
        Assert.Equal( (64, 36), (image.Width, image.Height) );
        Assert.Equal( SKColorType.Bgra8888, image.ColorType );
        Assert.Equal( SKAlphaType.Premul, image.AlphaType );
        Assert.True( image.ColorSpace?.IsSrgb );
        using var pixels = Pixels( image );
        Assert.Equal( new SKColor( 255, 0, 0 ), pixels.GetPixel( 0, 0 ) );
        Assert.Equal( new SKColor( 0, 255, 0 ), pixels.GetPixel( 63, 3 ) );
        Assert.Equal( new SKColor( 0, 0, 255 ), pixels.GetPixel( 3, 35 ) );
        Assert.Equal( new SKColor( 255, 255, 0 ), pixels.GetPixel( 60, 32 ) );
        Assert.Equal( new SKColor( 32, 48, 64 ), pixels.GetPixel( 9, 9 ) );
        Assert.Equal( new SKColor( 200, 200, 200 ), pixels.GetPixel( 8, 9 ) );
        for ( var x = 0; x < 64; x++ )
        {
            Assert.Equal( new SKColor( ( byte ) (4 * x), ( byte ) (4 * x), ( byte ) (4 * x) ), pixels.GetPixel( x, 18 ) );
        }
    }

    [Fact]
    public void PortraitFixtureKeepsItsOrientation( )
    {
        using var image = Decoded( "portrait-grid.png" );
        using var pixels = Pixels( image );
        Assert.Equal( (24, 40), (image.Width, image.Height) );
        Assert.Equal( new SKColor( 0, 255, 0 ), pixels.GetPixel( 23, 0 ) );
        Assert.Equal( new SKColor( 0, 0, 255 ), pixels.GetPixel( 0, 39 ) );
    }

    [Fact]
    public void AlphaIsPreservedAndPremultiplied( )
    {
        using var image = Decoded( "alpha-grid.png" );
        using var pixels = Pixels( image );

        // BGRA bytes: straight (255,0,0,128) premultiplies to red 128; (100,150,200,51) to 20/30/40.
        Assert.Equal( [0, 0, 255, 255], Bgra( pixels, 2, 2 ) );
        Assert.Equal( [0, 0, 128, 128], Bgra( pixels, 20, 2 ) );
        Assert.Equal( [64, 0, 0, 64], Bgra( pixels, 2, 20 ) );
        Assert.Equal( [0, 0, 0, 0], Bgra( pixels, 20, 20 ) );
        Assert.Equal( [40, 30, 20, 51], Bgra( pixels, 15, 15 ) );
    }

    [Fact]
    public void GammaTaggedImageIsConvertedToSrgb( )
    {
        using var image = Decoded( "tagged-srgb.png" );
        using var pixels = Pixels( image );

        // gAMA 45455 is a pure 1/2.2 power curve; the sRGB target re-encodes it with the sRGB curve.
        static byte Expected( int value )
        {
            var linear = Math.Pow( value / 255.0, 100000.0 / 45455.0 );
            var encoded = linear <= 0.0031308 ? 12.92 * linear : (1.055 * Math.Pow( linear, 1 / 2.4 )) - 0.055;

            return ( byte ) Math.Round( encoded * 255 );
        }

        void AssertNear( int source, byte actual ) => Assert.InRange( actual, Expected( source ) - 1, Expected( source ) + 1 );

        var background = pixels.GetPixel( 9, 9 );
        AssertNear( 32, background.Red );
        AssertNear( 48, background.Green );
        AssertNear( 64, background.Blue );
        Assert.NotEqual( new SKColor( 32, 48, 64 ), background );
        for ( var x = 0; x < 64; x++ )
        {
            AssertNear( 4 * x, pixels.GetPixel( x, 18 )
                .Red );
        }

        Assert.Equal( new SKColor( 255, 0, 0 ), pixels.GetPixel( 0, 0 ) );
    }

    [Fact]
    public void DecodedRasterDrawsOntoAnUntaggedSurfaceWithoutChangingValues( )
    {
        using var image = Decoded( "alpha-grid.png" );
        using var surface = SKSurface.Create( new SKImageInfo( image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul ) );
        surface.Canvas.Clear( SKColors.Transparent );
        surface.Canvas.DrawImage( image, 0, 0, SKSamplingOptions.Default );
        using var drawn = surface.Snapshot( );
        using var expected = Pixels( image );
        using var actual = Pixels( drawn );
        Assert.Equal( expected
            .GetPixelSpan( )
            .ToArray( ), actual
            .GetPixelSpan( )
            .ToArray( ) );
    }

    [Theory]
    [InlineData( "animated.png", nameof( PngRefusal.Animated ) )]
    [InlineData( "exif-orientation-6.png", nameof( PngRefusal.UnsupportedOrientation ) )]
    [InlineData( "truncated.png", nameof( PngRefusal.Truncated ) )]
    public void DecoderRefusesWhatAdmissionOrTheCodecRejects( string file, string reason ) => Assert.Equal( Enum.Parse<PngRefusal>( reason ),
        Assert.IsType<ScenePngDecode.Refused>( ScenePngDecoder.Decode( Fixture( file ) ) )
            .Reason );

    [Fact]
    public void CorruptImageDataIsRefusedByTheCodec( )
    {
        var data = OpaqueImageData( );
        data[2] = 0x07; // Deflate block type 3 is reserved.
        var corrupt = Png( Header( 64, 36, colorType: 2 ), Chunk( "IDAT", data ), Chunk( "IEND", [] ) );

        Assert.IsType<PngInspection.Accepted>( PngAdmission.Inspect( corrupt ) );
        Assert.Equal( PngRefusal.CorruptImageData, Assert.IsType<ScenePngDecode.Refused>( ScenePngDecoder.Decode( corrupt ) )
            .Reason );
    }

    [Fact]
    public void TruncationAfterTheFirstImageDataChunkIsReportedByTheCodec( )
    {
        var data = OpaqueImageData( );
        var png = Png( Header( 64, 36, colorType: 2 ), Chunk( "IDAT", data[..1000] ), Chunk( "IDAT", data[1000..] ), Chunk( "IEND", [] ) );
        var complete = Assert.IsType<ScenePngDecode.Decoded>( ScenePngDecoder.Decode( png ) );
        complete.Image.Dispose( );
        var truncated = png[..(8 + 25 + 1012 + 2000)];

        Assert.IsType<PngInspection.Accepted>( PngAdmission.Inspect( truncated ) );
        Assert.Equal( PngRefusal.CorruptImageData, Assert.IsType<ScenePngDecode.Refused>( ScenePngDecoder.Decode( truncated ) )
            .Reason );
    }

    private static byte[] OpaqueImageData( )
    {
        var png = Fixture( "opaque-grid.png" );
        var idat = png
            .AsSpan( )
            .IndexOf( "IDAT"u8 );

        var length = BinaryPrimitives.ReadInt32BigEndian( png.AsSpan( idat - 4 ) );

        return png
            .AsSpan( idat + 4, length )
            .ToArray( );
    }

    private static PngRefusal Refusal( byte[] png ) => Assert.IsType<PngInspection.Refused>( PngAdmission.Inspect( png ) ).Reason;

    private static SKImage Decoded( string file ) => Assert.IsType<ScenePngDecode.Decoded>( ScenePngDecoder.Decode( Fixture( file ) ) ).Image;

    private static SKBitmap Pixels( SKImage image )
    {
        var bitmap = new SKBitmap( new SKImageInfo( image.Width, image.Height, SKColorType.Bgra8888, SKAlphaType.Premul ) );
        Assert.True( image.ReadPixels( bitmap.Info, bitmap.GetPixels( ), bitmap.RowBytes, 0, 0 ) );

        return bitmap;
    }

    private static byte[] Bgra( SKBitmap bitmap, int x, int y ) => bitmap
        .GetPixelSpan( )
        .Slice( ((y * bitmap.Width) + x) * 4, 4 )
        .ToArray( );

    private static byte[] Fixture( string file ) => File.ReadAllBytes( Path.Combine( AppContext.BaseDirectory, "Fixtures", "ImageScenes", file ) );

    private static byte[] Png( params byte[][] chunks ) => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, .. chunks.SelectMany( chunk => chunk )];

    private static byte[] Header( uint width, uint height, byte bitDepth = 8, byte colorType = 6, byte interlace = 0 )
    {
        var data = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian( data, width );
        BinaryPrimitives.WriteUInt32BigEndian( data.AsSpan( 4 ), height );
        data[8] = bitDepth;
        data[9] = colorType;
        data[12] = interlace;

        return Chunk( "IHDR", data );
    }

    /// <summary>A placeholder IDAT; admission stops at its header and never reads the image data.</summary>
    private static byte[] Pixel( ) => Chunk( "IDAT", [0x78, 0x01] );

    private static byte[] Chunk( string type, byte[] data )
    {
        var body = ( byte[] ) [.. Encoding.ASCII.GetBytes( type ), .. data];
        var chunk = new byte[data.Length + 12];
        BinaryPrimitives.WriteUInt32BigEndian( chunk, ( uint ) data.Length );
        body.CopyTo( chunk, 4 );
        BinaryPrimitives.WriteUInt32BigEndian( chunk.AsSpan( 8 + data.Length ), IndependentCrc( body ) );

        return chunk;
    }

    /// <summary>zlib's CRC-32, read from the trailer of a gzip member.</summary>
    private static uint IndependentCrc( byte[] bytes )
    {
        using var buffer = new MemoryStream( );
        using ( var gzip = new GZipStream( buffer, CompressionLevel.Fastest, leaveOpen: true ) )
        {
            gzip.Write( bytes );
        }

        return BinaryPrimitives.ReadUInt32LittleEndian( buffer
            .GetBuffer( )
            .AsSpan( ( int ) buffer.Length - 8 ) );
    }

    private static byte[] Exif( bool bigEndian, params (ushort Tag, ushort Type, uint Count, ushort Value)[] entries )
    {
        var data = new byte[8 + 2 + (entries.Length * 12) + 4];
        "MM\0*"u8.CopyTo( data );
        if ( !bigEndian )
        {
            "II*\0"u8.CopyTo( data );
        }

        void U16( int offset, ushort value )
        {
            if ( bigEndian )
            {
                BinaryPrimitives.WriteUInt16BigEndian( data.AsSpan( offset ), value );
            }
            else
            {
                BinaryPrimitives.WriteUInt16LittleEndian( data.AsSpan( offset ), value );
            }
        }

        void U32( int offset, uint value )
        {
            if ( bigEndian )
            {
                BinaryPrimitives.WriteUInt32BigEndian( data.AsSpan( offset ), value );
            }
            else
            {
                BinaryPrimitives.WriteUInt32LittleEndian( data.AsSpan( offset ), value );
            }
        }

        U32( 4, 8 );
        U16( 8, ( ushort ) entries.Length );
        for ( var index = 0; index < entries.Length; index++ )
        {
            var offset = 10 + (index * 12);
            U16( offset, entries[index].Tag );
            U16( offset + 2, entries[index].Type );
            U32( offset + 4, entries[index].Count );
            U16( offset + 8, entries[index].Value );
        }

        return data;
    }
}
