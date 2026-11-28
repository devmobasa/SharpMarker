using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>Fallback keys when the compositor has supplied no usable keymap.</summary>
internal static class EvdevKeys
{
    internal static KeyCode Resolve( uint key ) => key switch
    {
        1 => KeyCode.Escape,
        14 => KeyCode.Backspace,
        15 => KeyCode.Tab,
        28 => KeyCode.Enter,
        103 => KeyCode.ArrowUp,
        105 => KeyCode.ArrowLeft,
        106 => KeyCode.ArrowRight,
        108 => KeyCode.ArrowDown,
        111 => KeyCode.Delete,
        _ => KeyCode.None
    };
}
