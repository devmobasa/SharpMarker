using System.Buffers.Binary;
using SharpMarker.DesktopPreview;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Images;

namespace SharpMarker.WindowsProof;

internal static unsafe class WindowsClipboardPng
{
    private const int ChunkOverhead = 12;

    private const int AllocationPadding = 4096;

    internal const int MaximumNativeBytes = SceneImageLimits.MaximumEncodedBytes + AllocationPadding;

    private static ReadOnlySpan<byte> Signature => [0x89, ( byte ) 'P', ( byte ) 'N', ( byte ) 'G', 0x0D, 0x0A, 0x1A, 0x0A];

    internal static byte[] Decode( nuint size, nint address )
    {
        if ( size > MaximumNativeBytes )
        {
            throw new PreviewClipboardException( WorkerNoticeId.PngTooManyBytes );
        }

        var block = new ReadOnlySpan<byte>( ( void* ) address, ( int ) size );
        var length = EncodedLength( block );
        if ( length > SceneImageLimits.MaximumEncodedBytes )
        {
            throw new PreviewClipboardException( WorkerNoticeId.PngTooManyBytes );
        }

        return block[..length].ToArray( );
    }

    // HGLOBAL reports the allocated size. Remove its trailing padding and leave validation to ImageImporter.
    private static int EncodedLength( ReadOnlySpan<byte> block )
    {
        if ( !block.StartsWith( Signature ) )
        {
            return block.Length;
        }

        var offset = Signature.Length;
        while ( block.Length - offset >= ChunkOverhead )
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian( block[offset..] );
            if ( length > block.Length - offset - ChunkOverhead )
            {
                break;
            }

            var end = offset + ChunkOverhead + ( int ) length;
            if ( length == 0 && block.Slice( offset + sizeof( int ), sizeof( int ) ).SequenceEqual( "IEND"u8 ) )
            {
                return block.Length - end <= AllocationPadding ? end : block.Length;
            }

            offset = end;
        }

        return block.Length;
    }
}
