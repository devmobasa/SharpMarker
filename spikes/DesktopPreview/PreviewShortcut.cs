using Avalonia.Input;

namespace SharpMarker.DesktopPreview;

internal readonly record struct PreviewShortcut( Key Key, KeyModifiers Modifiers )
{
    /// <summary>The drawing toggle a new profile registers on this system.</summary>
    internal static PreviewShortcut Default => OperatingSystem.IsMacOS( ) ? MacDefault : WindowsDefault;

    /// <summary>
    /// Control+Option+W on macOS. macOS 15 and later refuse global hotkeys with only Option or Option+Shift, Command+Shift letters belong
    /// to other apps (Safari, Finder, Mail), and the canvas's own Control chords take Control+Shift+D (Duplicate board) and
    /// Control+Option+D (Duplicate page).
    /// </summary>
    internal static PreviewShortcut MacDefault => new( Key.W, KeyModifiers.Control | KeyModifiers.Alt );

    /// <summary>Ctrl+Shift+D on Windows, where Ctrl+Alt is AltGr on many keyboard layouts and types characters.</summary>
    internal static PreviewShortcut WindowsDefault => new( Key.D, KeyModifiers.Control | KeyModifiers.Shift );

    internal bool IsValid => Key is >= Key.A and <= Key.Z && HasPrimaryModifier( ) && (Modifiers & ~AllowedModifiers) == 0;

    internal string Display => FormatGesture( windows: false );

    internal string WindowsDisplay => FormatGesture( windows: true );

    internal uint NativeKeyCode => LetterKeyCodes[( int ) Key - ( int ) Key.A];

    internal uint NativeModifiers => ToNativeModifiers( );

    internal bool HasEventModifiers( ulong flags )
    {
        foreach ( var (modifier, _, mask) in ModifierMap )
        {
            if ( Modifiers.HasFlag( modifier ) && (flags & mask) == 0 )
            {
                return false;
            }
        }

        return true;
    }

    private bool HasPrimaryModifier( ) => (Modifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0;

    private string FormatGesture( bool windows )
    {
        var parts = new List<string>( );
        foreach ( var (modifier, macLabel, windowsLabel) in ModifierLabels )
        {
            if ( Modifiers.HasFlag( modifier ) )
            {
                parts.Add( windows ? windowsLabel : macLabel );
            }
        }

        parts.Add( Key.ToString( ) );

        return string.Join( "+", parts );
    }

    private uint ToNativeModifiers( )
    {
        var result = 0u;
        foreach ( var (modifier, native, _) in ModifierMap )
        {
            if ( Modifiers.HasFlag( modifier ) )
            {
                result |= native;
            }
        }

        return result;
    }

    private const KeyModifiers AllowedModifiers = KeyModifiers.Control | KeyModifiers.Shift | KeyModifiers.Alt | KeyModifiers.Meta;

    // US ANSI virtual key codes, indexed by the unmodified letter A–Z.
    private static readonly uint[] LetterKeyCodes =
    [
        0x00, 0x0b, 0x08, 0x02, 0x0e, 0x03, 0x05, 0x04, 0x22, 0x26, 0x28, 0x25, 0x2e,
        0x2d, 0x1f, 0x23, 0x0c, 0x0f, 0x01, 0x11, 0x20, 0x09, 0x0d, 0x07, 0x10, 0x06
    ];

    // Carbon hotkey bits and CoreGraphics event-source flags use different positions (Events.h and CGEventTypes.h).
    private static readonly (KeyModifiers Modifier, uint Native, ulong EventMask)[] ModifierMap =
    [
        (KeyModifiers.Control, 1u << 12, 1UL << 18), (KeyModifiers.Shift, 1u << 9, 1UL << 17),
        (KeyModifiers.Alt, 1u << 11, 1UL << 19), (KeyModifiers.Meta, 1u << 8, 1UL << 20)
    ];

    private static readonly (KeyModifiers Modifier, string Mac, string Windows)[] ModifierLabels =
    [
        (KeyModifiers.Control, "Ctrl", "Ctrl"), (KeyModifiers.Shift, "Shift", "Shift"),
        (KeyModifiers.Alt, "Option", "Alt"), (KeyModifiers.Meta, "Cmd", "Win")
    ];
}
