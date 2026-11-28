namespace SharpMarker.Interaction.Input;

/// <summary>
/// The <see cref="KeyCode"/> values that are not keysyms. XKB keysyms are at most <see cref="MaximumKeysym"/> (29 bits: the X11 range
/// and the Unicode keysyms 0x01000000 to 0x0110ffff), so every value from <see cref="First"/> up can never come from a key. The side mouse
/// buttons use the first of them, so a button is a key to <see cref="KeyChord"/>, conflict detection, the palette and every other
/// place that handles shortcuts. <see cref="KeyChord.ResolveKeysym"/> maps any keysym in the range to <see cref="KeyCode.None"/>.
/// </summary>
public static class ReservedKeyCodes
{
    /// <summary>The highest keysym XKB can produce (XKB_KEYSYM_MAX).</summary>
    public const uint MaximumKeysym = 0x1fffffff;

    /// <summary>The first reserved value; every value from here to <see cref="uint.MaxValue"/> is reserved.</summary>
    public const uint First = 0xf0000000;

    public static bool IsReserved( uint value ) => value >= First;

    public static bool IsReserved( KeyCode key ) => IsReserved( ( uint ) key );
}
