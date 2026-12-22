using SharpMarker.Config;
using static SharpMarker.Config.BindingModifiers;

namespace SharpMarker.TestSupport;

/// <summary>One key press on one keyboard layout and the shortcut that it is.</summary>
/// <param name="Layouts">The XKB symbols of the layouts, such as <c>us+ru:2</c>.</param>
/// <param name="Active">The index of the active layout.</param>
/// <param name="EvdevKey">The key by its place on the keyboard.</param>
/// <param name="Keysym">What the press gives.</param>
/// <param name="Unshifted">What the key gives alone.</param>
/// <param name="Shortcut">The binding as Settings records it, or null where no binding can name the press.</param>
/// <param name="LatinKey">For a key of another script, the key that the window system names for it from a Latin layout.</param>
public sealed record LayoutChord( string Layouts, uint Active, uint EvdevKey, BindingModifiers Modifiers, uint Keysym, uint Unshifted, string? Shortcut,
    string? LatinKey = null );

/// <summary>
/// What key presses mean as shortcuts on common layouts. The overlay's tests and those of the shortcut recorder both read this table, so
/// the two cannot come to name one press differently.
/// </summary>
public static class LayoutChords
{
    public static IReadOnlyList<LayoutChord> All { get; } =
    [
        new( "fr", 0, 16, Ctrl, 'a', 'a', "Ctrl+A" ),
        new( "fr", 0, 44, Ctrl, 'w', 'w', "Ctrl+W" ),
        new( "fr", 0, 2, Ctrl | Shift, '1', '&', "Ctrl+Shift+1" ),
        new( "fr", 0, 2, Shift, '1', '&', "1" ),
        new( "fr", 0, 2, None, '&', '&', null ),
        new( "fr", 0, 3, None, 0xe9, 0xe9, null ),
        new( "fr", 0, 7, Ctrl, '-', '-', "Ctrl+-" ),
        new( "fr", 0, 7, Ctrl | Shift, '6', '-', "Ctrl+Shift+-" ),
        new( "fr", 0, 13, Ctrl | Shift, '+', '=', "Ctrl+Shift+=" ),
        new( "fr", 0, 51, Shift, '.', ';', "." ),
        new( "fr", 0, 52, Shift, '/', ':', "/" ),
        new( "fr", 0, 26, None, 0xfe52, 0xfe52, null ),
        new( "be", 0, 3, Ctrl | Shift, '2', 0xe9, "Ctrl+Shift+2" ),
        new( "be", 0, 7, Ctrl | Shift, '6', 0xa7, "Ctrl+Shift+6" ),
        new( "be", 0, 53, Ctrl | Shift, '+', '=', "Ctrl+Shift+=" ),
        new( "de", 0, 21, Ctrl, 'z', 'z', "Ctrl+Z" ),
        new( "de", 0, 44, Ctrl, 'y', 'y', "Ctrl+Y" ),
        new( "de", 0, 8, Shift, '/', '7', "Shift+7" ),
        new( "de", 0, 27, Ctrl, '+', '+', "Ctrl+Shift+=" ),
        new( "de", 0, 27, Ctrl | Shift, '*', '+', "Ctrl+Shift+=" ),
        new( "de", 0, 51, Shift, ';', ',', ";" ),
        new( "de", 0, 39, None, 0xf6, 0xf6, null ),
        new( "de", 0, 43, None, '#', '#', null ),
        new( "gb", 0, 3, Shift, '"', '2', "Shift+2" ),
        new( "gb", 0, 4, Ctrl | Shift, 0xa3, '3', "Ctrl+Shift+3" ),
        new( "gb", 0, 40, Shift, '@', '\'', null ),
        new( "gb", 0, 86, None, '\\', '\\', "\\" ),
        new( "us(intl)", 0, 7, Shift, 0xfe52, '6', "Shift+6" ),
        new( "us(intl)", 0, 39, None, ';', ';', ";" ),
        new( "us(intl)", 0, 40, None, 0xfe51, 0xfe51, null ),
        new( "us(intl)", 0, 41, None, 0xfe50, 0xfe50, null ),
        new( "us+ru:2", 1, 44, Ctrl, 0x6d1, 0x6d1, "Ctrl+Z", "Z" ),
        new( "us+ru:2", 1, 33, Shift, 0x6e1, 0x6c1, "Shift+F", "F" ),
        new( "us+ru:2", 1, 26, None, 0x6c8, 0x6c8, "[", "OemOpenBrackets" ),
        new( "us+ru:2", 1, 4, Shift, 0x6b0, '3', "Shift+3" ),
        new( "us+ru:2", 1, 53, None, '.', '.', "." ),
        new( "gr", 0, 44, Ctrl, 0x7e6, 0x7e6, "Ctrl+Z", "Z" ),
        new( "gr", 0, 33, None, 0x7f6, 0x7f6, "F", "F" ),
        new( "gr", 0, 16, None, ';', ';', ";" ),
        new( "il", 0, 44, Ctrl, 0xce6, 0xce6, "Ctrl+Z", "Z" ),
        new( "il", 0, 33, None, 0xceb, 0xceb, "F", "F" ),
        new( "il", 0, 33, Shift, 'F', 0xceb, "Shift+F", "F" ),
        new( "il", 0, 16, None, '/', '/', "/" )
    ];
}
