using System.Buffers.Binary;
using System.Text;

namespace SharpMarker.Tooling.Tests;

/// <summary>
/// Reads the chunk types of an Apple icon image (.icns): the magic <c>icns</c> and the file length, then chunks of a four-character
/// type and a big-endian length that counts its own eight-byte header.
/// </summary>
internal static class MacIconChunks
{
    private const int HeaderBytes = 8;

    private const int TypeBytes = 4;

    internal static IReadOnlyList<string> Read( byte[] file )
    {
        Assert.True( file.Length >= HeaderBytes, "The icon is shorter than its header." );
        Assert.Equal( "icns", Encoding.ASCII.GetString( file, 0, TypeBytes ) );
        Assert.Equal( file.Length, ReadLength( file, 0 ) );

        var types = new List<string>( );
        var offset = HeaderBytes;
        while ( offset < file.Length )
        {
            var length = ReadLength( file, offset );
            Assert.InRange( length, HeaderBytes + 1, file.Length - offset );

            types.Add( Encoding.ASCII.GetString( file, offset, TypeBytes ) );
            offset += length;
        }

        return types;
    }

    private static int ReadLength( byte[] file, int offset ) => BinaryPrimitives.ReadInt32BigEndian( file.AsSpan( offset + TypeBytes, TypeBytes ) );
}
