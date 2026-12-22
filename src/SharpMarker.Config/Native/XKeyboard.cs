using System.Runtime.InteropServices;

namespace SharpMarker.Config.Native;

/// <summary>Asks the X server's keymap what a key gives alone, which a key event does not say.</summary>
public static partial class XKeyboard
{
    private const string Library = "libX11.so.6";

    private const string OpenDisplayEntryPoint = "XOpenDisplay";

    private const string CloseDisplayEntryPoint = "XCloseDisplay";

    private const string KeysymEntryPoint = "XkbKeycodeToKeysym";

    /// <summary>The bits of a key event's state that hold the active layout.</summary>
    private const int LayoutShift = 13;

    private const ulong LayoutMask = 0x3;

    private const uint LastKeycode = 255;

    /// <summary>
    /// The keysym of <paramref name="keycode"/> with no modifiers, in the layout that a key event's <paramref name="state"/> names, or null
    /// when there is no X display to ask or the key gives nothing.
    /// </summary>
    public static uint? UnshiftedKeysym( uint keycode, ulong state )
    {
        if ( keycode > LastKeycode )
        {
            return null;
        }

        try
        {
            return ReadUnshifted( ( byte ) keycode, ( int ) ((state >> LayoutShift) & LayoutMask) );
        }
        catch ( Exception exception ) when ( exception is DllNotFoundException or EntryPointNotFoundException )
        {
            return null;
        }
    }

    private static uint? ReadUnshifted( byte keycode, int layout )
    {
        var display = OpenDisplay( null );
        if ( display == 0 )
        {
            return null;
        }

        try
        {
            var keysym = KeycodeToKeysym( display, keycode, layout, 0 );

            // A key that is the same in every layout, such as F1, has only the first.
            if ( keysym == 0 )
            {
                keysym = KeycodeToKeysym( display, keycode, 0, 0 );
            }

            return keysym == 0 ? null : ( uint ) keysym;
        }
        finally
        {
            _ = CloseDisplay( display );
        }
    }

    [LibraryImport( Library, EntryPoint = OpenDisplayEntryPoint, StringMarshalling = StringMarshalling.Utf8 )]
    private static partial nint OpenDisplay( string? name );

    [LibraryImport( Library, EntryPoint = CloseDisplayEntryPoint )]
    private static partial int CloseDisplay( nint display );

    [LibraryImport( Library, EntryPoint = KeysymEntryPoint )]
    private static partial nuint KeycodeToKeysym( nint display, byte keycode, int layout, int level );
}
