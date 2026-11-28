using System.Buffers.Binary;
using SharpMarker.DesktopPreview;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Clipboard;

namespace SharpMarker.WindowsProof;

/// <summary>A little-endian payload length followed by the shared editable-ink codec bytes.</summary>
internal static unsafe class WindowsClipboardShapes
{
    private const int HeaderBytes = sizeof( int );

    // GlobalSize can include allocator padding. Keep the payload limit independently of the native block limit.
    private const int AllocationPadding = 4096;

    internal const int MaximumNativeBytes = ShapeClipboardCodec.MaximumBytes + HeaderBytes + AllocationPadding;

    internal static int SizeFor( int length )
    {
        if ( length <= 0 || length > ShapeClipboardCodec.MaximumBytes )
        {
            throw new PreviewClipboardException( WorkerNoticeId.ShapeClipboardByteLimit );
        }

        return HeaderBytes + length;
    }

    internal static void Pack( ReadOnlySpan<byte> payload, Span<byte> block )
    {
        BinaryPrimitives.WriteInt32LittleEndian( block, payload.Length );
        payload.CopyTo( block[HeaderBytes..] );
    }

    internal static byte[] Decode( nuint size, nint address )
    {
        if ( size > MaximumNativeBytes )
        {
            throw new PreviewClipboardException( WorkerNoticeId.ShapeClipboardByteLimit );
        }

        if ( size < HeaderBytes )
        {
            throw new PreviewClipboardException( WorkerNoticeId.ShapeClipboardDamaged );
        }

        var block = new ReadOnlySpan<byte>( ( void* ) address, ( int ) size );
        var length = BinaryPrimitives.ReadInt32LittleEndian( block );
        if ( length > ShapeClipboardCodec.MaximumBytes )
        {
            throw new PreviewClipboardException( WorkerNoticeId.ShapeClipboardByteLimit );
        }

        if ( length <= 0 || length > block.Length - HeaderBytes )
        {
            throw new PreviewClipboardException( WorkerNoticeId.ShapeClipboardDamaged );
        }

        return block.Slice( HeaderBytes, length ).ToArray( );
    }
}
