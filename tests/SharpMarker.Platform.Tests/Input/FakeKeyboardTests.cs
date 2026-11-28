using System.Runtime.InteropServices;
using System.Text;
using global::Wayland;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Win32.SafeHandles;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[CollectionDefinition( "Native environment", DisableParallelization = true )]
public sealed class NativeEnvironmentCollection;

[Collection( "Native environment" )]
public sealed class FakeKeyboardTests
{
    [Fact( Timeout = 10_000 )]
    public void KeyboardReceivesAUsKeymapThroughARealFileDescriptor( )
    {
        using var compositor = new FakeWaylandCompositor( new FakeGlobal( 104, "wl_seat", 5 ) );
        using var socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var display = WaylandDisplay.Connect( compositor.SocketPath, NullLogger.Instance );
        var registry = display.CreateRegistry( );
        display.Roundtrip( );
        var seat = registry.BindGlobal( 104, 5, WlSeat.BindFactory );
        var keyboard = seat.GetKeyboard( );
        var listener = new KeyboardListener( );
        keyboard.Events = listener;
        display.Roundtrip( );
        Assert.NotNull( listener.Keymap );
        var context = xkb_context_new( 0 );
        Assert.NotEqual( nint.Zero, context );
        try
        {
            var map = xkb_keymap_new_from_string( context, listener.Keymap, 1, 0 );
            Assert.NotEqual( nint.Zero, map );
            try
            {
                var state = xkb_state_new( map );
                Assert.NotEqual( nint.Zero, state );
                try
                {
                    Assert.Equal( 0x61u, xkb_state_key_get_one_sym( state, 38 ) );
                }
                finally
                {
                    xkb_state_unref( state );
                }
            }
            finally
            {
                xkb_keymap_unref( map );
            }
        }
        finally
        {
            xkb_context_unref( context );
        }

        Assert.Null( compositor.Failure );
        keyboard.DestroyProxy( );
        seat.DestroyProxy( );
        registry.DestroyProxy( );
    }

    private sealed class KeyboardListener : WlKeyboard.IEvents
    {
        public string? Keymap { get; private set; }

        public void OnKeymap( WlKeyboard.KeymapFormatEnum format, int fd, uint size )
        {
            using var stream = new FileStream( new SafeFileHandle( fd, ownsHandle: true ), FileAccess.Read );
            var bytes = new byte[checked(( int ) size)];
            stream.ReadExactly( bytes );
            Assert.Equal( WlKeyboard.KeymapFormatEnum.XkbV1, format );
            Assert.Equal( 0, bytes[^1] );
            Keymap = Encoding.UTF8.GetString( bytes.AsSpan( 0, bytes.Length - 1 ) );
        }

        public void OnEnter( uint serial, WlSurface surface, ReadOnlySpan<int> keys )
        {
        }

        public void OnLeave( uint serial, WlSurface surface )
        {
        }

        public void OnKey( uint serial, uint time, uint key, WlKeyboard.KeyStateEnum state )
        {
        }

        public void OnModifiers( uint serial, uint modsDepressed, uint modsLatched, uint modsLocked, uint group )
        {
        }

        public void OnRepeatInfo( int rate, int delay )
        {
        }
    }

    [DllImport( "libxkbcommon.so.0" )]
    private static extern nint xkb_context_new( uint flags );

    [DllImport( "libxkbcommon.so.0" )]
    private static extern void xkb_context_unref( nint context );

    [DllImport( "libxkbcommon.so.0" )]
    private static extern nint xkb_keymap_new_from_string( nint context, [MarshalAs( UnmanagedType.LPUTF8Str )] string text, uint format, uint flags );

    [DllImport( "libxkbcommon.so.0" )]
    private static extern nint xkb_state_new( nint map );

    [DllImport( "libxkbcommon.so.0" )]
    private static extern uint xkb_state_key_get_one_sym( nint state, uint key );

    [DllImport( "libxkbcommon.so.0" )]
    private static extern void xkb_state_unref( nint state );

    [DllImport( "libxkbcommon.so.0" )]
    private static extern void xkb_keymap_unref( nint map );
}
