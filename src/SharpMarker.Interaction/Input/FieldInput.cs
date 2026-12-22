using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

/// <summary>What input does to a single-line text field, the same in every field.</summary>
internal static class FieldInput
{
    /// <summary>
    /// What an input method sends, or null for any other input. While it composes it owns every key: Escape gives the composition up, and
    /// no other key reaches the surface.
    /// </summary>
    internal static FieldEdit? Composition( InputEvent input, bool composing ) => input switch
    {
        TextPreedit preedit => new FieldEdit.Compose( preedit.Text, preedit.CursorEnd, preedit.CandidateRect ),
        TextCommit commit => new FieldEdit.Commit( commit.Text, commit.DeleteBefore, commit.DeleteAfter, commit.ReplaceSelection ),
        KeyEvent { Pressed: true, Key: KeyCode.Escape } when composing => new FieldEdit.DropComposition( ),
        KeyEvent { Pressed: true } when composing => new FieldEdit.KeepComposition( ),
        _ => null
    };

    /// <summary>What a key does to the field, or null when the field has no use for it.</summary>
    internal static FieldEdit? Key( KeyEvent key )
    {
        var ctrl = key.Mods.HasFlag( Modifiers.Ctrl );
        var shift = key.Mods.HasFlag( Modifiers.Shift );

        return key.Key switch
        {
            KeyCode.ArrowLeft => new FieldEdit.Move( CaretMove.Previous, shift ),
            KeyCode.ArrowRight => new FieldEdit.Move( CaretMove.Next, shift ),
            KeyCode.Home => new FieldEdit.Move( CaretMove.Start, shift ),
            KeyCode.End => new FieldEdit.Move( CaretMove.End, shift ),
            KeyCode.Backspace or KeyCode.Delete => new FieldEdit.Delete( key.Key == KeyCode.Backspace, ctrl ),
            KeyCode.A when key.Mods == Modifiers.Ctrl => new FieldEdit.SelectAll( ),
            KeyCode.U when key.Mods == Modifiers.Ctrl => new FieldEdit.Clear( ),
            KeyCode.Z when key.Mods is Modifiers.Ctrl or (Modifiers.Ctrl | Modifiers.Shift) => new FieldEdit.Undo( shift ),
            _ when key.Mods is Modifiers.None or Modifiers.Shift && key.Text.Length > 0 => new FieldEdit.Insert( key.Text ),
            _ => null
        };
    }

    /// <summary>
    /// What a key does to a field that shows no caret or selection, as in a panel's header: its text is only added to at the end, cut back
    /// or cleared.
    /// </summary>
    internal static FieldEdit? KeyAtEnd( KeyEvent key )
    {
        var edit = Key( key );

        return edit is FieldEdit.Insert or FieldEdit.Delete { Backwards: true } or FieldEdit.Clear ? edit : null;
    }

    internal static bool IsPaste( InputEvent input ) => input is KeyEvent { Pressed: true, Key: KeyCode.V, Mods: Modifiers.Ctrl };
}
