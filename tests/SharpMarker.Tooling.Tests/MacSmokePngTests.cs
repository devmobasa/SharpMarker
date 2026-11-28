using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace SharpMarker.Tooling.Tests;

public sealed class MacSmokePngTests
{
    [Fact]
    public void PngValidationDecodesInkAndRejectsWrongDeviceSizeTransparencyAndTruncation( )
    {
        var ink = Png( opaque: true );
        MacSmokePng.Validate( ink, 1, 1 );

        Assert.Throws<InvalidDataException>( ( ) => MacSmokePng.Validate( ink, 2, 1 ) );
        Assert.Throws<InvalidDataException>( ( ) => MacSmokePng.Validate( Png( opaque: false ), 1, 1 ) );
        Assert.ThrowsAny<IOException>( ( ) => MacSmokePng.Validate( ink[..^10], 1, 1 ) );
    }

    internal static byte[] Png( bool opaque )
    {
        using var output = new MemoryStream( );
        output.Write( [137, 80, 78, 71, 13, 10, 26, 10] );
        WriteChunk( output, "IHDR", [0, 0, 0, 1, 0, 0, 0, 1, 8, 6, 0, 0, 0] );
        using var encoded = new MemoryStream( );
        using ( var compression = new ZLibStream( encoded, CompressionLevel.Fastest, leaveOpen: true ) )
        {
            compression.Write( [0, 255, 0, 0, opaque ? byte.MaxValue : ( byte ) 0] );
        }

        WriteChunk( output, "IDAT", encoded.ToArray( ) );
        WriteChunk( output, "IEND", [] );

        return output.ToArray( );
    }

    private static void WriteChunk( Stream output, string kind, byte[] bytes )
    {
        var tag = Encoding.ASCII.GetBytes( kind );
        Span<byte> number = stackalloc byte[sizeof( int )];
        BinaryPrimitives.WriteInt32BigEndian( number, bytes.Length );
        output.Write( number );
        output.Write( tag );
        output.Write( bytes );
        var crc = uint.MaxValue;
        foreach ( var value in tag.Concat( bytes ) )
        {
            crc ^= value;
            for ( var bit = 0; bit < BitsPerByte; bit++ )
            {
                crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : CrcPolynomial);
            }
        }

        BinaryPrimitives.WriteUInt32BigEndian( number, ~crc );
        output.Write( number );
    }

    private const int BitsPerByte = 8;

    private const uint CrcPolynomial = 0xedb88320;
}
