using System.Buffers.Binary;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace SharpMarker.TestSupport;

/// <summary>Linux SCM_RIGHTS transport for the fixture's wl_keyboard.keymap event.</summary>
internal static unsafe class DescriptorSender
{
    private const string UsKeymap = """
                                    xkb_keymap {
                                        xkb_keycodes { include "evdev+aliases(qwerty)" };
                                        xkb_types { include "complete" };
                                        xkb_compatibility { include "complete" };
                                        xkb_symbols { include "pc+us+inet(evdev)" };
                                    };
                                    """;

    public static void SendKeymap( Socket socket, uint keyboard )
    {
        using var descriptor = new SafeFileHandle( memfd_create( "test-keymap", 1 ), ownsHandle: true );
        if ( descriptor.IsInvalid )
        {
            throw new IOException( "memfd_create failed." );
        }

        using var file = new FileStream( descriptor, FileAccess.ReadWrite );
        var keymap = Encoding.UTF8.GetBytes( UsKeymap + '\0' );
        file.Write( keymap );
        file.Flush( );
        file.Position = 0;
        var bytes = new byte[16];
        BinaryPrimitives.WriteUInt32LittleEndian( bytes, keyboard );
        BinaryPrimitives.WriteUInt32LittleEndian( bytes.AsSpan( 4 ), 16u << 16 );
        BinaryPrimitives.WriteUInt32LittleEndian( bytes.AsSpan( 8 ), 1 );
        BinaryPrimitives.WriteUInt32LittleEndian( bytes.AsSpan( 12 ), ( uint ) keymap.Length );

        // cmsghdr is 16 bytes on Linux x64; CMSG_SPACE(sizeof(int)) is 24.
        byte* control = stackalloc byte[24];
        new Span<byte>( control, 24 ).Clear( );
        *( nuint* ) control = 20;
        *( int* ) (control + 8) = 1;
        *( int* ) (control + 12) = 1;
        *( int* ) (control + 16) = checked(( int ) descriptor.DangerousGetHandle( ));
        fixed ( byte* data = bytes )
        {
            var vector = new IoVector { Base = data, Length = ( nuint ) bytes.Length };
            var message = new MessageHeader
            {
                Vectors = &vector,
                VectorCount = 1,
                Control = control,
                ControlLength = 24
            };

            if ( sendmsg( checked(( int ) socket.Handle), ref message, 0x4000 ) != bytes.Length )
            {
                throw new IOException( $"sendmsg keymap failed: errno {Marshal.GetLastPInvokeError( )}." );
            }
        }
    }

    [StructLayout( LayoutKind.Sequential )]
    internal struct IoVector
    {
        public void* Base;

        public nuint Length;
    }

    [StructLayout( LayoutKind.Sequential )]
    internal struct MessageHeader
    {
        public void* Name;

        public uint NameLength;

        public IoVector* Vectors;

        public nuint VectorCount;

        public void* Control;

        public nuint ControlLength;

        public int Flags;
    }

    [DllImport( "libc", SetLastError = true )]
    private static extern int memfd_create( [MarshalAs( UnmanagedType.LPUTF8Str )] string name, uint flags );

    [DllImport( "libc", SetLastError = true )]
    private static extern nint sendmsg( int socket, ref MessageHeader message, int flags );
}
