using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>Owns the compositor keymap and its serialized modifier state.</summary>
internal sealed class KeyboardLayout : IDisposable
{
    private readonly XkbHandle _context;

    private readonly XkbHandle _keymap;

    private readonly XkbHandle _state;

    public KeyboardLayout( string keymap )
    {
        _context = new XkbHandle( XkbNative.ContextNew( 0 ), XkbResource.Context );
        _keymap = new XkbHandle( _context.IsInvalid ? 0 : XkbNative.KeymapNew( _context, keymap, 1, 0 ), XkbResource.Keymap );
        _state = _keymap.IsInvalid ? new XkbHandle( 0, XkbResource.State ) : new XkbHandle( XkbNative.StateNew( _keymap ), XkbResource.State );
        if ( _context.IsInvalid || _keymap.IsInvalid || _state.IsInvalid )
        {
            Dispose( );

            throw new InvalidDataException( "The compositor keyboard layout could not be loaded." );
        }
    }

    public void UpdateModifiers( uint depressed, uint latched, uint locked, uint group )
    {
        XkbNative.UpdateMask( _state, depressed, latched, locked, 0, 0,
            group );

        Modifiers = ActiveModifiers( );
    }

    public string Text( uint evdevKey )
    {
        var value = XkbNative.KeyUtf32( _state, evdevKey + 8 );

        return Rune.TryCreate( value, out var rune ) && !Rune.IsControl( rune ) ? rune.ToString( ) : string.Empty;
    }

    /// <summary>
    /// What the key shows as, for display: the character of its keysym, in any script and whatever modifiers are held, upper-cased, or a
    /// dead key's accent; null for keys with neither, such as modifiers.
    /// </summary>
    public string? Symbol( uint evdevKey )
    {
        var symbol = XkbNative.KeySym( _state, evdevKey + 8 );
        var value = XkbNative.KeysymUtf32( symbol );
        if ( Rune.TryCreate( value, out var rune ) && !Rune.IsControl( rune ) && !Rune.IsWhiteSpace( rune ) )
        {
            return rune
                .ToString( )
                .ToUpperInvariant( );
        }

        return DeadKey( symbol );
    }

    /// <summary>A dead key's accent, or "Dead key" for the dead keysyms without a common accent; null for other keysyms.</summary>
    internal static string? DeadKey( uint symbol ) => symbol switch
    {
        0xfe50 => "Dead `",
        0xfe51 => "Dead ´",
        0xfe52 => "Dead ^",
        0xfe53 => "Dead ~",
        0xfe54 => "Dead ¯",
        0xfe57 => "Dead ¨",
        0xfe5a => "Dead ˇ",
        0xfe5b => "Dead ¸",
        0xfe90 => "Dead _",
        >= 0xfe50 and <= 0xfe93 => "Dead key",
        _ => null
    };

    /// <summary>The modifiers held, worked out when the state changes rather than with four name lookups for each pointer or pen event.</summary>
    public Modifiers Modifiers { get; private set; }

    private Modifiers ActiveModifiers( ) => (Active( "Control" ) ? Modifiers.Ctrl : Modifiers.None) |
                                            (Active( "Shift" ) ? Modifiers.Shift : Modifiers.None) |
                                            (Active( "Mod1" ) ? Modifiers.Alt : Modifiers.None) |
                                            (Active( "Mod4" ) ? Modifiers.Super : Modifiers.None);

    private bool Active( string modifier ) => XkbNative.ModifierActive( _state, modifier, 1u << 3 ) > 0;

    /// <summary>Resolve symbols in the active group at level zero as well as the shifted state.</summary>
    public KeyChord ResolveChord( uint evdevKey )
    {
        var key = evdevKey + 8;
        var symbol = XkbNative.KeySym( _state, key );
        // Borrowed from _keymap; valid only while _keymap stays alive (used again below).
        var count = XkbNative.SymbolsByLevel( _keymap, key, XkbNative.KeyLayout( _state, key ), 0, out var plain );
        var unmodified = count > 0 && plain != 0 ? ( uint ) Marshal.ReadInt32( plain ) : symbol;
        var shiftIndex = XkbNative.ModifierIndex( _keymap, "Shift" );
        var consumed = shiftIndex < 32 && (XkbNative.ConsumedModifiers( _state, key ) & (1u << ( int ) shiftIndex)) != 0;

        return KeyChord.ResolveKeysym( symbol, Modifiers, consumed, unmodified );
    }

    public void UpdateKey( uint evdevKey, bool pressed )
    {
        XkbNative.UpdateKey( _state, evdevKey + 8, pressed ? 1 : 0 );
        Modifiers = ActiveModifiers( );
    }

    public bool Repeats( uint evdevKey ) => XkbNative.KeyRepeats( _keymap, evdevKey + 8 ) != 0;

    public void Dispose( )
    {
        _state.Dispose( );
        _keymap.Dispose( );
        _context.Dispose( );
    }
}

internal enum XkbResource
{
    Context,
    Keymap,
    State
}

internal sealed class XkbHandle : SafeHandleZeroOrMinusOneIsInvalid
{
    private readonly XkbResource _resource;

    public XkbHandle( nint pointer, XkbResource resource ) : base( true )
    {
        _resource = resource;
        SetHandle( pointer );
    }

    // Each xkb allocation has a matching unref; handles never escape this adapter.
    protected override bool ReleaseHandle( )
    {
        switch ( _resource )
        {
            case XkbResource.Context:
                XkbNative.ContextUnref( handle );

                break;
            case XkbResource.Keymap:
                XkbNative.KeymapUnref( handle );

                break;
            case XkbResource.State:
                XkbNative.StateUnref( handle );

                break;
        }

        return true;
    }
}

internal static partial class XkbNative
{
    [LibraryImport( LocalNames.LibxkbcommonSo0, EntryPoint = LocalNames.XkbStateKeyGetLayout )]
    internal static partial uint KeyLayout( XkbHandle state, uint key );

    [LibraryImport( LocalNames.LibxkbcommonSo0, EntryPoint = LocalNames.XkbKeymapKeyGetSymsByLevel )]
    internal static partial int SymbolsByLevel( XkbHandle keymap, uint key, uint layout, uint level, out nint symbols );

    [LibraryImport( LocalNames.LibxkbcommonSo0, EntryPoint = LocalNames.XkbStateUpdateKey )]
    internal static partial uint UpdateKey( XkbHandle state, uint key, int direction );

    private const string Library = "libxkbcommon.so.0";

    [LibraryImport( Library, EntryPoint = LocalNames.XkbContextNew )]
    internal static partial nint ContextNew( uint flags );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbKeymapNewFromString, StringMarshalling = StringMarshalling.Utf8 )]
    internal static partial nint KeymapNew( XkbHandle context, string keymap, uint format, uint flags );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbStateNew )]
    internal static partial nint StateNew( XkbHandle keymap );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbContextUnref )]
    internal static partial void ContextUnref( nint context );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbKeymapUnref )]
    internal static partial void KeymapUnref( nint keymap );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbStateUnref )]
    internal static partial void StateUnref( nint state );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbStateUpdateMask )]
    internal static partial uint UpdateMask( XkbHandle state, uint depressed, uint latched, uint locked, uint depressedLayout, uint latchedLayout,
        uint lockedLayout );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbStateKeyGetUtf32 )]
    internal static partial uint KeyUtf32( XkbHandle state, uint key );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbStateKeyGetOneSym )]
    internal static partial uint KeySym( XkbHandle state, uint key );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbKeysymToUtf32 )]
    internal static partial uint KeysymUtf32( uint symbol );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbStateModNameIsActive, StringMarshalling = StringMarshalling.Utf8 )]
    internal static partial int ModifierActive( XkbHandle state, string name, uint components );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbStateKeyGetConsumedMods )]
    internal static partial uint ConsumedModifiers( XkbHandle state, uint key );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbKeymapModGetIndex, StringMarshalling = StringMarshalling.Utf8 )]
    internal static partial uint ModifierIndex( XkbHandle keymap, string name );

    [LibraryImport( Library, EntryPoint = LocalNames.XkbKeymapKeyRepeats )]
    internal static partial int KeyRepeats( XkbHandle keymap, uint key );
}

file static class LocalNames
{
    internal const string LibxkbcommonSo0 = "libxkbcommon.so.0";

    internal const string XkbContextNew = "xkb_context_new";

    internal const string XkbContextUnref = "xkb_context_unref";

    internal const string XkbKeymapKeyGetSymsByLevel = "xkb_keymap_key_get_syms_by_level";

    internal const string XkbKeymapKeyRepeats = "xkb_keymap_key_repeats";

    internal const string XkbKeymapModGetIndex = "xkb_keymap_mod_get_index";

    internal const string XkbKeymapNewFromString = "xkb_keymap_new_from_string";

    internal const string XkbKeymapUnref = "xkb_keymap_unref";

    internal const string XkbKeysymToUtf32 = "xkb_keysym_to_utf32";

    internal const string XkbStateKeyGetConsumedMods = "xkb_state_key_get_consumed_mods";

    internal const string XkbStateKeyGetLayout = "xkb_state_key_get_layout";

    internal const string XkbStateKeyGetOneSym = "xkb_state_key_get_one_sym";

    internal const string XkbStateKeyGetUtf32 = "xkb_state_key_get_utf32";

    internal const string XkbStateModNameIsActive = "xkb_state_mod_name_is_active";

    internal const string XkbStateNew = "xkb_state_new";

    internal const string XkbStateUnref = "xkb_state_unref";

    internal const string XkbStateUpdateKey = "xkb_state_update_key";

    internal const string XkbStateUpdateMask = "xkb_state_update_mask";
}
