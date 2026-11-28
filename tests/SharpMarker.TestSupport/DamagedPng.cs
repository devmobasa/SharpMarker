using System.Buffers.Binary;
using System.Text;

namespace SharpMarker.TestSupport;

/// <summary>How a test damages a PNG after its encoder wrote it.</summary>
public enum PngDamage
{
    LastByteRemoved, CutInsideImageData, ImageDataByteFlipped, BytesAfterTheEnd, HeaderNotFirst, FinalImageDataRemoved
}

/// <summary>A real PNG damaged after it was encoded, as a cut transfer or a broken copy leaves it, for tests that it reaches no sink.</summary>
public static class DamagedPng
{
    /// <summary>The PNG signature's length, where the first chunk starts.</summary>
    private const int FirstChunk = 8;

    /// <summary>A chunk's length field, type and CRC around its data.</summary>
    private const int ChunkOverhead = 12;

    /// <summary>Where a chunk's type starts, after its length field.</summary>
    private const int TypeOffset = 4;

    private const int TypeBytes = 4;

    private const string ImageDataType = "IDAT";

    public static byte[] Of( byte[] png, PngDamage damage )
    {
        var chunks = ImageDataChunks( png );
        var (first, bytes) = chunks[0];
        var middle = first + bytes / 2;

        return damage switch
        {
            PngDamage.LastByteRemoved => png[..^1],
            PngDamage.CutInsideImageData => png[..middle],
            PngDamage.ImageDataByteFlipped => Flipped( png, middle ),
            PngDamage.BytesAfterTheEnd => [.. png, 0, 0, 0, 0],
            PngDamage.HeaderNotFirst => HeaderSecond( png ),
            PngDamage.FinalImageDataRemoved => WithoutFinalImageData( png, chunks ),
            _ => throw new ArgumentOutOfRangeException( nameof( damage ) )
        };
    }

    /// <summary>Where each <c>IDAT</c> chunk starts, at its length field, and its bytes with its length, type and CRC.</summary>
    private static List<(int Offset, int Bytes)> ImageDataChunks( byte[] png )
    {
        var chunks = new List<(int Offset, int Bytes)>( );
        for ( var offset = FirstChunk; offset < png.Length; offset += ChunkOverhead + ChunkLength( png, offset ) )
        {
            if ( Encoding.ASCII.GetString( png, offset + TypeOffset, TypeBytes ) == ImageDataType )
            {
                chunks.Add( (offset, ChunkOverhead + ChunkLength( png, offset )) );
            }
        }

        return chunks;
    }

    private static int ChunkLength( byte[] png, int offset ) => ( int ) BinaryPrimitives.ReadUInt32BigEndian( png.AsSpan( offset ) );

    private static byte[] Flipped( byte[] png, int index )
    {
        var damaged = png.ToArray( );
        damaged[index] ^= 0xFF;

        return damaged;
    }

    /// <summary>The PNG with its header chunk and the chunk after it swapped.</summary>
    private static byte[] HeaderSecond( byte[] png )
    {
        var second = FirstChunk + ChunkOverhead + ChunkLength( png, FirstChunk );
        var third = second + ChunkOverhead + ChunkLength( png, second );

        return [.. png[..FirstChunk], .. png[second..third], .. png[FirstChunk..second], .. png[third..]];
    }

    /// <summary>The PNG without its last <c>IDAT</c> chunk; the chunks before it, every CRC and the end stay intact.</summary>
    private static byte[] WithoutFinalImageData( byte[] png, List<(int Offset, int Bytes)> chunks )
    {
        Assert.True( chunks.Count > 1, "The PNG must keep image data once its last IDAT chunk is removed." );
        var (offset, bytes) = chunks[^1];

        return [.. png[..offset], .. png[(offset + bytes)..]];
    }
}
