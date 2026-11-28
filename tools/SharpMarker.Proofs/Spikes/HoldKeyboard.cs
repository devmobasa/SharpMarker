using System.Runtime.InteropServices;
using System.Text;
using VirtualKeyboardUnstable;
using Wayland;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Proofs.Spikes;

/// <summary>A fixed US evdev keyboard. Every command sends a real key event and acknowledges a compositor roundtrip.</summary>
internal sealed class HoldKeyboard : IDisposable, WlRegistry.IEvents
{
    private readonly PrivateWayland _connection;

    private readonly HashSet<uint> _down = [];

    private WlSeat? _seat;

    private ZwpVirtualKeyboardManagerV1? _manager;

    private ZwpVirtualKeyboardV1? _keyboard;

    private uint _modifiers;

    public static int Run( string socket )
    {
        using var keyboard = new HoldKeyboard( socket );
        keyboard.Initialize( Path.GetDirectoryName( socket )! );
        Console.WriteLine( "ready" );
        while ( Console.ReadLine( ) is { } line )
        {
            var parts = line.Split( ' ' );
            if ( parts is [LocalNames.Quit, var finalId] )
            {
                Proof.Require( keyboard._down.Count == 0, "The keyboard fixture still has pressed keys." );
                Console.WriteLine( "ack " + finalId );

                return 0;
            }

            if ( parts is [LocalNames.Release, var releaseId] )
            {
                keyboard.ReleaseAll( );
                Console.WriteLine( "ack " + releaseId );

                continue;
            }

            Proof.Require( parts is [LocalNames.Down or LocalNames.Up, _, _], "Invalid keyboard fixture command." );
            keyboard.Key( parts[0] == LocalNames.Down, parts[1] );
            Console.WriteLine( "ack " + parts[2] );
        }

        throw new ProofFailure( "Keyboard command stream ended without quit." );
    }

    private HoldKeyboard( string socket )
    {
        _connection = new PrivateWayland( socket, this );
    }

    private void Initialize( string runtime )
    {
        _connection.Roundtrip( );
        var manager = _manager ?? throw new ProofFailure( "No virtual keyboard manager." );
        _keyboard = manager.CreateVirtualKeyboard( _seat ?? throw new ProofFailure( "No private seat." ) );
        var path = Path.Combine( runtime, LocalNames.HoldKeymap );
        File.WriteAllBytes( path, Encoding.UTF8.GetBytes( HoldKeymap.Create( ) + "\0" ) );
        using var map = File.OpenRead( path );
        _keyboard.Keymap( 1, map
            .SafeFileHandle.DangerousGetHandle( )
            .ToInt32( ), checked(( uint ) map.Length) );

        _keyboard.Modifiers( 0, 0, 0, 0 );
        _connection.Roundtrip( );
    }

    private void Key( bool down, string name )
    {
        // Linux input-event-codes.h, with a full evdev keymap (XKB uses these codes + 8).
        var (code, modifier) = KeyCode( name );
        Proof.Require( down ? _down.Add( code ) : _down.Remove( code ), "Duplicate or unmatched keyboard edge: " + name );
        var keyboard = _keyboard ?? throw new InvalidOperationException( "Keyboard not initialized." );
        keyboard.Key( unchecked(( uint ) Environment.TickCount64), code, down ? 1u : 0u );
        _modifiers = down ? _modifiers | modifier : _modifiers & ~modifier;
        keyboard.Modifiers( _modifiers, 0, 0, 0 );
        _connection.Roundtrip( );
    }

    internal static (uint Code, uint Modifier) KeyCode( string name ) => name switch
    {
        TokenNames.H => (35u, 0u),
        LocalNames.X => (45u, 0u),
        LocalNames.Shift => (42u, 1u),
        LocalNames.Super => (125u, 64u),
        LocalNames.Alt => (56u, 8u),
        LocalNames.ScrollLock => (70u, 0u),
        LocalNames.F4 => (62u, 0u),
        LocalNames.F3 => (61u, 0u),
        LocalNames.Right => (106u, 0u),
        LocalNames.Space => (57u, 0u),
        _ => throw new ProofFailure( "Unknown fixture key: " + name )
    };

    private void ReleaseAll( )
    {
        var keyboard = _keyboard ?? throw new InvalidOperationException( "Keyboard not initialized." );
        foreach ( var code in _down )
        {
            keyboard.Key( unchecked(( uint ) Environment.TickCount64), code, 0 );
        }

        _down.Clear( );
        _modifiers = 0;
        keyboard.Modifiers( 0, 0, 0, 0 );
        _connection.Roundtrip( );
    }

    public void Dispose( )
    {
        try
        {
            _keyboard?.Destroy( );
            _manager?.DestroyProxy( );
            _seat?.DestroyProxy( );
        }
        finally
        {
            _connection.Dispose( );
        }
    }

    void WlRegistry.IEvents.OnGlobal( uint name, string @interface, uint version )
    {
        if ( @interface == LocalNames.WlSeat )
        {
            _seat = _connection.Registry.Bind( name, WlSeat.BindFactory, 1 );
        }

        if ( @interface == LocalNames.ZwpVirtualKeyboardManagerV1 )
        {
            _manager = _connection.Registry.Bind( name, ZwpVirtualKeyboardManagerV1.BindFactory, 1 );
        }
    }

    void WlRegistry.IEvents.OnGlobalRemove( uint name )
    {
    }
}

/// <summary>The native library owns the context and map; its exported text uses malloc/free.</summary>
internal static unsafe partial class HoldKeymap
{
    public static string Create( )
    {
        var context = ContextNew( 2 ); // XKB_CONTEXT_NO_ENVIRONMENT_NAMES
        Proof.Require( context != 0, "xkb_context_new failed." );
        nint map = 0;
        nint text = 0;
        try
        {
            fixed ( byte* rules = "evdev\0"u8, model = "pc105\0"u8, layout = "us\0"u8, empty = "\0"u8 )
            {
                var names = new Names
                {
                    Rules = rules,
                    Model = model,
                    Layout = layout,
                    Variant = empty,
                    Options = empty
                };

                map = KeymapNew( context, &names, 0 );
            }

            Proof.Require( map != 0, "xkb_keymap_new_from_names failed." );
            text = KeymapText( map, 1 );

            return Marshal.PtrToStringUTF8( text ) ?? throw new ProofFailure( "No keymap text." );
        }
        finally
        {
            Free( text );
            if ( map != 0 )
            {
                KeymapUnref( map );
            }

            ContextUnref( context );
        }
    }

    [StructLayout( LayoutKind.Sequential )]
    private struct Names
    {
        public byte* Rules;

        public byte* Model;

        public byte* Layout;

        public byte* Variant;

        public byte* Options;
    }

    [LibraryImport( LocalNames.LibxkbcommonSo0, EntryPoint = LocalNames.XkbContextNew )]
    private static partial nint ContextNew( uint flags );

    [LibraryImport( LocalNames.LibxkbcommonSo0, EntryPoint = LocalNames.XkbContextUnref )]
    private static partial void ContextUnref( nint context );

    [LibraryImport( LocalNames.LibxkbcommonSo0, EntryPoint = LocalNames.XkbKeymapNewFromNames )]
    private static partial nint KeymapNew( nint context, Names* names, uint flags );

    [LibraryImport( LocalNames.LibxkbcommonSo0, EntryPoint = LocalNames.XkbKeymapUnref )]
    private static partial void KeymapUnref( nint map );

    [LibraryImport( LocalNames.LibxkbcommonSo0, EntryPoint = LocalNames.XkbKeymapGetAsString )]
    private static partial nint KeymapText( nint map, uint format );

    [LibraryImport( LocalNames.LibcSo6, EntryPoint = ConfigTokens.NativeNames.Free )]
    private static partial void Free( nint pointer );
}

file static class LocalNames
{
    internal const string Alt = "Alt";

    internal const string Down = "down";

    internal const string F3 = "F3";

    internal const string F4 = "F4";

    internal const string HoldKeymap = "hold-keymap";

    internal const string LibcSo6 = "libc.so.6";

    internal const string LibxkbcommonSo0 = "libxkbcommon.so.0";

    internal const string Quit = "quit";

    internal const string Release = "release";

    internal const string Right = "Right";

    internal const string ScrollLock = "ScrollLock";

    internal const string Shift = "Shift";

    internal const string Space = "Space";

    internal const string Super = "Super";

    internal const string Up = "up";

    internal const string WlSeat = "wl_seat";

    internal const string X = "X";

    internal const string XkbContextNew = "xkb_context_new";

    internal const string XkbContextUnref = "xkb_context_unref";

    internal const string XkbKeymapGetAsString = "xkb_keymap_get_as_string";

    internal const string XkbKeymapNewFromNames = "xkb_keymap_new_from_names";

    internal const string XkbKeymapUnref = "xkb_keymap_unref";

    internal const string ZwpVirtualKeyboardManagerV1 = "zwp_virtual_keyboard_manager_v1";
}
