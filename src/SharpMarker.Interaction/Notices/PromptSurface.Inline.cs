using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;

namespace SharpMarker.Interaction.Notices;

internal sealed record InlinePrompt( Rect2 Anchor, string Initial, int MaximumCharacters, string Placeholder, string Hint, string LengthHint );

internal sealed partial class PromptSurface
{
    private const float InlineGapPixels = 4;

    private TextPreedit? _composition;

    private DisplayNode? _inlineField;

    private TextInputSnapshot? _inlineInput;

    private TextInputSnapshot InlineTextInput( TextEditorBuffer editor, Rect2 bounds )
    {
        var anchor = editor.Anchor ?? editor.Caret;
        if ( _inlineInput is { } input && input.Text == editor.Text && input.Caret == editor.Caret &&
             input.Anchor == anchor && input.CursorRect == bounds )
        {
            return input;
        }

        _inlineInput = new( editor.Text, bounds, editor.Caret, anchor );

        return _inlineInput;
    }

    private DisplayNode InlineField( NodeKey key, Rect2 bounds, InlinePrompt prompt, TextEditorBuffer editor )
    {
        var preedit = _composition?.Text ?? "";
        var preeditCaret = _composition?.CursorEnd ?? 0;
        var anchor = editor.Anchor ?? editor.Caret;
        if ( _inlineField is { Payload: InlineTextFieldVisual current } node && node.Bounds == bounds &&
             current.Text == editor.Text && current.Caret == editor.Caret && current.Anchor == anchor &&
             current.Preedit == preedit && current.PreeditCaret == preeditCaret )
        {
            return node;
        }

        var error = editor.Text.AsSpan( ).Trim( ).Length > prompt.MaximumCharacters;
        var field = new InlineTextFieldVisual( editor.Text, preedit, editor.Caret, anchor, prompt.Placeholder, error, Focused: true )
        {
            PreeditCaret = preeditCaret
        };
        _inlineField = new( key, bounds, NodeSpace.Screen, field );

        return _inlineField;
    }

    private Rect2 InlineBounds( Rect2 free, Rect2 anchor, float width, float height )
    {
        var top = anchor.Bottom + InlineGapPixels;
        if ( top + height > free.Bottom )
        {
            top = anchor.Top - InlineGapPixels - height;
        }

        var x = Math.Clamp( anchor.Left, free.Left, free.Right - width );
        var y = Math.Clamp( top, free.Top, free.Bottom - height );

        return new( x, y, x + width, y + height );
    }

    private Outcome InlineKey( KeyEvent key, TextEditorBuffer editor )
    {
        switch ( key )
        {
            case { Key: KeyCode.A, Mods: Modifiers.Ctrl }:
                editor.Select( 0, editor.Text.Length );
                break;

            case { Key: KeyCode.Backspace or KeyCode.Delete }:
                editor.Delete( key.Key == KeyCode.Backspace, key.Mods.HasFlag( Modifiers.Ctrl ) );
                break;

            case { Key: KeyCode.ArrowLeft or KeyCode.ArrowRight or KeyCode.Home or KeyCode.End }:
                MoveInlineCaret( key, editor );
                break;

            case { Mods: Modifiers.None or Modifiers.Shift, Text.Length: > 0 }:
                editor.Replace( key.Text.ReplaceLineEndings( " " ), typing: true, join: true );
                break;
        }

        return Outcome.Consumed;
    }

    private static void MoveInlineCaret( KeyEvent key, TextEditorBuffer editor )
    {
        var offset = key.Key switch
        {
            KeyCode.Home => 0,
            KeyCode.End => editor.Text.Length,
            KeyCode.ArrowLeft => editor.Previous( editor.Caret ),
            _ => editor.Next( editor.Caret )
        };

        editor.Move( offset, key.Mods.HasFlag( Modifiers.Shift ) );
    }
}
