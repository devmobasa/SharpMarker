using System.Buffers.Binary;
using System.IO.Compression;

namespace SharpMarker.Tooling;

/// <summary>Decode the bounded, noninterlaced 8-bit RGB/RGBA PNGs emitted by the smoke exporter; verify actual ink alpha.</summary>
internal static class MacSmokePng
{
    internal static void Validate( byte[] png, int expectedWidth, int expectedHeight )
    {
        using var chunks = new MemoryStream( png, writable: false );
        Span<byte> signature = stackalloc byte[SignatureBytes];
        chunks.ReadExactly( signature );
        Require( signature.SequenceEqual( Signature ), "Invalid PNG signature." );
        var width = 0;
        var height = 0;
        var channels = 0;
        using var compressed = new MemoryStream( );
        var ended = false;
        Span<byte> kind = stackalloc byte[ChunkTypeBytes];
        while ( chunks.Position < chunks.Length )
        {
            var length = ReadInt( chunks );
            chunks.ReadExactly( kind );
            Require( length >= 0 && length <= chunks.Length - chunks.Position - CrcBytes, "Invalid PNG chunk length." );
            var data = new byte[length];
            chunks.ReadExactly( data );
            _ = ReadInt( chunks );
            if ( kind.SequenceEqual( "IHDR"u8 ) )
            {
                Require( length == HeaderBytes, "Invalid PNG header." );
                width = BinaryPrimitives.ReadInt32BigEndian( data );
                height = BinaryPrimitives.ReadInt32BigEndian( data.AsSpan( HeightOffset ) );
                channels = ReadChannels( data );
            }
            else if ( kind.SequenceEqual( "IDAT"u8 ) )
            {
                compressed.Write( data );
            }
            else if ( kind.SequenceEqual( "IEND"u8 ) )
            {
                ended = true;

                break;
            }
        }

        Require( ended && channels > 0 && width == expectedWidth && height == expectedHeight && width > 0 && height > 0 &&
            ( long ) width * height <= MaximumPixels, "PNG device-pixel dimensions differ or exceed the budget." );
        compressed.Position = 0;
        using var decoded = new ZLibStream( compressed, CompressionMode.Decompress );
        var stride = checked(width * channels);
        var previous = new byte[stride];
        var row = new byte[stride];
        var ink = false;
        for ( var y = 0; y < height; y++ )
        {
            var filter = decoded.ReadByte( );
            decoded.ReadExactly( row );
            Unfilter( row, previous, channels, filter );
            ink |= HasInk( row, channels );
            (row, previous) = (previous, row);
        }

        Require( decoded.ReadByte( ) == -1 && ink, "PNG is oversized or contains no ink pixels." );
    }

    private static int ReadChannels( byte[] header )
    {
        Require( header[DepthOffset] == ByteDepth && header[CompressionOffset] == 0 && header[FilterOffset] == 0 && header[InterlaceOffset] == 0,
            "Unsupported PNG encoding." );

        return header[ColourOffset] switch
        {
            RgbColour => RgbChannels,
            RgbaColour => RgbaChannels,
            _ => throw new InvalidDataException( "Expected RGB or RGBA PNG." )
        };
    }

    private static bool HasInk( byte[] row, int channels )
    {
        if ( channels == RgbChannels )
        {
            return true;
        }

        for ( var index = AlphaOffset; index < row.Length; index += channels )
        {
            if ( row[index] != 0 )
            {
                return true;
            }
        }

        return false;
    }

    private static void Unfilter( byte[] row, byte[] previous, int channels, int filter )
    {
        for ( var index = 0; index < row.Length; index++ )
        {
            var left = index >= channels ? row[index - channels] : 0;
            var above = previous[index];
            var upperLeft = index >= channels ? previous[index - channels] : 0;
            var add = filter switch
            {
                0 => 0,
                1 => left,
                2 => above,
                3 => (left + above) / 2,
                4 => Paeth( left, above, upperLeft ),
                _ => throw new InvalidDataException( "Invalid PNG filter." )
            };
            row[index] = unchecked(( byte ) (row[index] + add));
        }
    }

    private static int Paeth( int left, int above, int upperLeft )
    {
        var predictor = left + above - upperLeft;
        var a = Math.Abs( predictor - left );
        var b = Math.Abs( predictor - above );
        var c = Math.Abs( predictor - upperLeft );
        if ( a <= b && a <= c )
        {
            return left;
        }

        return b <= c ? above : upperLeft;
    }

    private static int ReadInt( Stream input )
    {
        Span<byte> bytes = stackalloc byte[sizeof( int )];
        input.ReadExactly( bytes );

        return BinaryPrimitives.ReadInt32BigEndian( bytes );
    }

    private static void Require( bool condition, string message )
    {
        if ( !condition )
        {
            throw new InvalidDataException( message );
        }
    }

    private static ReadOnlySpan<byte> Signature => [137, 80, 78, 71, 13, 10, 26, 10];

    private const int SignatureBytes = 8;

    private const int ChunkTypeBytes = 4;

    private const int CrcBytes = 4;

    private const int HeaderBytes = 13;

    private const int HeightOffset = 4;

    private const int DepthOffset = 8;

    private const int ColourOffset = 9;

    private const int CompressionOffset = 10;

    private const int FilterOffset = 11;

    private const int InterlaceOffset = 12;

    private const int ByteDepth = 8;

    private const int RgbColour = 2;

    private const int RgbaColour = 6;

    private const int RgbChannels = 3;

    private const int RgbaChannels = 4;

    private const int AlphaOffset = 3;

    private const long MaximumPixels = 64L * 1024 * 1024;
}
