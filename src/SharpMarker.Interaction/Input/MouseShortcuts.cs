namespace SharpMarker.Interaction.Input;

/// <summary>
/// Mouse side buttons and stylus barrel buttons as shortcut keys. They never reach a surface as pointer buttons: the runtime reads each press and
/// release as the press and release of the reserved key, so a binding, its owner rules and a command that waits for the release all work
/// as they do for a keyboard key.
/// </summary>
internal static class MouseShortcuts
{
    internal static bool IsShortcutButton( MouseButton button ) => button is >= MouseButton.Back and <= MouseButton.StylusSecondary;

    /// <summary>A mouse side button's key, as opposed to a keyboard key or a stylus barrel's.</summary>
    internal static bool IsMouseKey( KeyCode key ) => key is >= KeyCode.MouseBack and <= KeyCode.MouseExtra4;

    internal static bool TryKey( MouseButton button, out KeyCode key )
    {
        key = button switch
        {
            MouseButton.Back => KeyCode.MouseBack,
            MouseButton.Forward => KeyCode.MouseForward,
            MouseButton.Extra1 => KeyCode.MouseExtra1,
            MouseButton.Extra2 => KeyCode.MouseExtra2,
            MouseButton.Extra3 => KeyCode.MouseExtra3,
            MouseButton.Extra4 => KeyCode.MouseExtra4,
            MouseButton.StylusPrimary => KeyCode.StylusPrimary,
            MouseButton.StylusSecondary => KeyCode.StylusSecondary,
            _ => KeyCode.None
        };

        return key != KeyCode.None;
    }

    /// <summary>The key event a side button's press or release stands for, or the input itself when it is anything else.</summary>
    internal static InputEvent AsKey( InputEvent input )
    {
        if ( input is not PointerButton button || !TryKey( button.Button, out var key ) )
        {
            return input;
        }

        return new KeyEvent( button.Timestamp, key, "", button.Pressed, false, button.Mods ) { StylusTool = button.StylusTool };
    }
}
