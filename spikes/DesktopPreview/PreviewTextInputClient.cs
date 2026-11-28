using Avalonia;
using Avalonia.Input.TextInput;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

/// <summary>The existing router owns editing; this client supplies AppKit's surrounding text and candidate position.</summary>
internal sealed class PreviewTextInputClient( PreviewCanvas canvas, PreviewSession session ) : TextInputMethodClient
{
    private TextInputSnapshot? _snapshot;

    public override Visual TextViewVisual => canvas;

    public override bool SupportsPreedit => true;

    public override bool SupportsSurroundingText => true;

    public override string SurroundingText => _snapshot?.Text ?? "";

    public override Rect CursorRectangle => _snapshot is { CursorRect: var rect } ? new( rect.Left, rect.Top, rect.Width, rect.Height ) : default;

    // AppKit selects only while replacing text: setMarkedText then sends Backspace and the new marked text, so the old preedit may go.
    public override TextSelection Selection
    {
        get => _snapshot is { } text ? new( text.Anchor, text.Caret ) : default;
        set
        {
            if ( !canvas.Drawing || !canvas.IsFocused || _snapshot is null || IsCurrentRange( value ) )
            {
                return;
            }

            session.Handle( new TextSelectionChanged( session.Now, value.Start, value.End ) );
            canvas.RequestFrame( );
        }
    }

    public override void SetPreeditText( string? preeditText ) => SetPreeditText( preeditText, null );

    public override void SetPreeditText( string? preeditText, int? cursorPos )
    {
        if ( !canvas.Drawing || !canvas.IsFocused || _snapshot is null )
        {
            return;
        }

        var text = preeditText ?? "";
        var caret = Math.Clamp( cursorPos ?? text.Length, 0, text.Length );
        session.Handle( new TextPreedit( session.Now, text, caret, caret ) );
        canvas.RequestFrame( );
    }

    internal void Update( TextInputSnapshot? snapshot )
    {
        if ( _snapshot == snapshot )
        {
            return;
        }

        _snapshot = snapshot;
        RaiseSurroundingTextChanged( );
        RaiseSelectionChanged( );
        RaiseCursorRectangleChanged( );
    }

    internal void Reset( ) => RequestReset( );

    // AppKit stores ranges in forward order, so an echoed backward selection keeps its caret end.
    private bool IsCurrentRange( TextSelection value )
    {
        var current = Selection;

        return Math.Min( value.Start, value.End ) == Math.Min( current.Start, current.End ) &&
               Math.Max( value.Start, value.End ) == Math.Max( current.Start, current.End );
    }
}
