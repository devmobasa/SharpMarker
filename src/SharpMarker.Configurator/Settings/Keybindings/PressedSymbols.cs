using Avalonia.Input;
using SharpMarker.Config.Native;

namespace SharpMarker.Configurator;

/// <summary>What a key press gives on the active layout: its keysym with the modifiers held, and the one the key gives alone.</summary>
internal readonly record struct PressedSymbols( uint Keysym, uint Unshifted )
{
    /// <summary>The symbols of a press in an X11 window, or null where the window system does not name them.</summary>
    internal static PressedSymbols? Read( KeyEventArgs args )
    {
        if ( args.PlatformKeyInfo is not { Format: KnownPlatformKeyInfoFormats.X11, ScanCode: { } keycode, VirtualKey: { } keysym, Modifiers: { } state } ||
             XKeyboard.UnshiftedKeysym( keycode, state ) is not { } unshifted )
        {
            return null;
        }

        return new( keysym, unshifted );
    }
}
