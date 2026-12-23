using System.Buffers.Binary;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace SharpMarker.TestSupport;

/// <summary>Linux SCM_RIGHTS transport for the descriptors that a client sends beside its requests.</summary>
internal static unsafe class DescriptorReceiver
{
    /// <summary>The most descriptors libwayland sends in one message.</summary>
    private const int MaximumDescriptors = 28;

    /// <summary>The size of <c>cmsghdr</c> on 64-bit Linux; the descriptors follow it.</summary>
    private const int ControlHeaderBytes = 16;

    private const int ControlBytes = ControlHeaderBytes + MaximumDescriptors * sizeof( int );

    /// <summary><c>MSG_CMSG_CLOEXEC</c> - a child process inherits none of the received descriptors.</summary>
    private const int CloseOnExec = 0x40000000;

    /// <summary><c>MSG_CTRUNC</c> - the kernel closed descriptors that did not fit, or for which this process had no free number.</summary>
    private const int ControlTruncated = 0x8;

    /// <summary><c>EINTR</c>.</summary>
    private const int Interrupted = 4;

    /// <summary>
    /// Waits for bytes, reads them into <paramref name="bytes"/> and adds the descriptors sent with them to <paramref name="descriptors"/>, in
    /// the order they were sent. Returns how many bytes arrived, 0 when the client closed the connection.
    /// </summary>
    internal static int Receive( Socket socket, Span<byte> bytes, Queue<SafeFileHandle> descriptors )
    {
        var handle = socket.SafeHandle;
        var control = stackalloc byte[ControlBytes];
        var message = new DescriptorSender.MessageHeader { VectorCount = 1, Control = control, ControlLength = ControlBytes };
        int read;
        fixed ( byte* data = bytes )
        {
            var vector = new DescriptorSender.IoVector { Base = data, Length = ( nuint ) bytes.Length };
            message.Vectors = &vector;
            read = Receive( handle, ref message );
        }

        TakeDescriptors( new( control, checked(( int ) message.ControlLength) ), descriptors );
        if ( (message.Flags & ControlTruncated) != 0 )
        {
            throw new InvalidOperationException( $"Descriptors were lost: more than {MaximumDescriptors} in one message, or no free number in this process." );
        }

        // Disposing the socket on another thread ends the wait with 0 bytes too, but then the client did not hang up.
        ObjectDisposedException.ThrowIf( handle.IsClosed, socket );

        return read;
    }

    private static int Receive( SafeHandle socket, ref DescriptorSender.MessageHeader message )
    {
        while ( true )
        {
            var read = recvmsg( socket, ref message, CloseOnExec );
            if ( read >= 0 )
            {
                return checked(( int ) read);
            }

            var error = Marshal.GetLastPInvokeError( );
            if ( error != Interrupted )
            {
                throw new SocketException( error );
            }
        }
    }

    /// <summary>The kernel puts all descriptors of one receive into one control message, and this socket asks for no other kind.</summary>
    private static void TakeDescriptors( ReadOnlySpan<byte> control, Queue<SafeFileHandle> descriptors )
    {
        if ( control.Length < ControlHeaderBytes )
        {
            return;
        }

        var length = checked(( int ) BinaryPrimitives.ReadUInt64LittleEndian( control ));
        foreach ( var descriptor in MemoryMarshal.Cast<byte, int>( control[ControlHeaderBytes..length] ) )
        {
            descriptors.Enqueue( new( descriptor, ownsHandle: true ) );
        }
    }

    // The socket goes in as its handle, so that disposing it on another thread ends a blocked read.
    [DllImport( "libc", SetLastError = true )]
    private static extern nint recvmsg( SafeHandle socket, ref DescriptorSender.MessageHeader message, int flags );
}
