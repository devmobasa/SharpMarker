using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>
/// The evdev button codes of linux/input-event-codes.h that wl_pointer reports, and the buttons they stand for, as Wayscriber maps them.
/// Native tablet barrels use the same code table through TryMapStylus.
/// </summary>
internal static class EvdevButtons
{
    internal const uint Left = 0x110;

    internal const uint Right = 0x111;

    internal const uint Middle = 0x112;

    internal const uint Side = 0x113;

    internal const uint Extra = 0x114;

    internal const uint Forward = 0x115;

    internal const uint Back = 0x116;

    internal const uint Task = 0x117;

    internal const uint Extra2 = 0x118;

    internal const uint Extra3 = 0x119;

    internal const uint Extra4 = 0x11a;

    internal const uint StylusPrimary = 0x14b;

    internal const uint StylusSecondary = 0x14c;

    internal static bool TryMapStylus( uint code, out MouseButton button )
    {
        button = code switch
        {
            StylusPrimary => MouseButton.StylusPrimary,
            StylusSecondary => MouseButton.StylusSecondary,
            _ => default
        };

        return code is StylusPrimary or StylusSecondary;
    }

    /// <summary>The button a code stands for, or false for a code the overlay does not use.</summary>
    internal static bool TryMap( uint code, out MouseButton button )
    {
        button = code switch
        {
            Left => MouseButton.Left,
            Right => MouseButton.Right,
            Middle => MouseButton.Middle,
            Side or Back => MouseButton.Back,
            Extra or Forward => MouseButton.Forward,
            Task => MouseButton.Extra1,
            Extra2 => MouseButton.Extra2,
            Extra3 => MouseButton.Extra3,
            Extra4 => MouseButton.Extra4,
            _ => MouseButton.Left
        };

        return code is >= Left and <= Extra4;
    }

    /// <summary>True for the buttons that are shortcuts: Back, Forward and Extra1 to Extra4.</summary>
    internal static bool IsSide( MouseButton button ) => button is >= MouseButton.Back and <= MouseButton.Extra4;

    /// <summary>The held-button flag of a button.</summary>
    internal static PointerButtons Flag( MouseButton button ) => ( PointerButtons ) (1 << ( int ) button);
}
