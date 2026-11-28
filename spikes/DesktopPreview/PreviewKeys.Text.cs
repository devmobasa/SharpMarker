using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewKeys
{
    private static KeyEvent? TextCommand( KeyEvent input )
    {
        var modifiers = input.Mods & ~Modifiers.Shift;
        if ( modifiers == Modifiers.Super && input.Key is KeyCode.C or KeyCode.X or KeyCode.V )
        {
            return input with { Mods = (input.Mods & ~Modifiers.Super) | Modifiers.Ctrl };
        }

        if ( modifiers == Modifiers.Super && input.Key is KeyCode.ArrowLeft or KeyCode.ArrowRight )
        {
            var key = input.Key == KeyCode.ArrowLeft ? KeyCode.Home : KeyCode.End;
            return input with { Key = key, Mods = input.Mods & ~Modifiers.Super };
        }

        if ( modifiers == Modifiers.Alt && input.Key is KeyCode.ArrowLeft or KeyCode.ArrowRight or KeyCode.Backspace or KeyCode.Delete )
        {
            return input with { Mods = (input.Mods & ~Modifiers.Alt) | Modifiers.Ctrl };
        }

        return null;
    }
}
