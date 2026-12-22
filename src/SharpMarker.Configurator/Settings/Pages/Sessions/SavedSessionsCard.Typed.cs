using Avalonia.Controls;

namespace SharpMarker.Configurator;

internal sealed partial class SavedSessionsCard
{
    /// <summary>What was typed in the rows and not used yet, by session and box, so it survives the rows being built again.</summary>
    private readonly Dictionary<RowPart, string> _typed = [];

    /// <summary>The boxes of the rows shown now, with the text each one starts from.</summary>
    private readonly Dictionary<RowPart, (TextBox Box, string Initial)> _boxes = [];

    /// <summary>The buttons of the rows shown now.</summary>
    private readonly Dictionary<RowPart, Button> _buttons = [];

    /// <summary>The button that had the focus when an action or a question began; Refresh belongs to no session.</summary>
    private RowPart? _focus;

    /// <summary>Which of the two clears the question was about last, to go back to it.</summary>
    private string _clearPart = SavedSessionsNames.Clear;

    private void KeepTyped( )
    {
        foreach ( var (part, (box, initial)) in _boxes )
        {
            var text = box.Text ?? "";
            if ( text == initial )
            {
                _typed.Remove( part );
            }
            else
            {
                _typed[part] = text;
            }
        }

        _boxes.Clear( );
        _buttons.Clear( );
    }

    /// <summary>Lets the boxes of a session that an action has changed start again from their defaults.</summary>
    private void DropTyped( string path )
    {
        foreach ( var part in _boxes.Keys.Concat( _typed.Keys ).Where( part => part.Path == path ).ToArray( ) )
        {
            _boxes.Remove( part );
            _typed.Remove( part );
        }
    }

    private Control? Focused( ) => TopLevel.GetTopLevel( _list )?.FocusManager?.GetFocusedElement( ) as Control;

    private void RememberFocus( )
    {
        if ( Focused( ) is not { } focused )
        {
            _focus = null;

            return;
        }

        if ( focused == _refresh )
        {
            _focus = new RowPart( "", SavedSessionsNames.Refresh );

            return;
        }

        _focus = _buttons
            .Where( pair => pair.Value == focused )
            .Select( pair => pair.Key )
            .FirstOrDefault( );
    }

    /// <summary>The session an action moved keeps the focus at its new path.</summary>
    private void FollowFocus( string changed, string? path )
    {
        if ( _focus?.Path == changed && path is not null && _items.All( item => item.Entry.Path != changed ) )
        {
            _focus = _focus with { Path = path };
        }
    }

    /// <summary>
    /// Focuses the button that had the focus before the rows were built again, unless something else has taken it since. A question takes
    /// it to Cancel and gives it back to the button that asked. Refresh takes it when the session has left the list.
    /// </summary>
    private void RestoreFocus( )
    {
        if ( _focus is not { } focus )
        {
            return;
        }

        _focus = null;
        if ( _card is not { IsEffectivelyVisible: true } || Focused( ) is not null )
        {
            return;
        }

        var button = _buttons.GetValueOrDefault( focus ) ??
            _buttons.GetValueOrDefault( focus with { Part = SavedSessionsNames.CancelClear } ) ??
            _buttons.GetValueOrDefault( focus with { Part = _clearPart } ) ??
            _refresh;

        button.Focus( );
    }

    /// <summary>One control of one session's row: the session's file and the part of the control's name after the row's number.</summary>
    private sealed record RowPart( string Path, string Part );

    /// <summary>A box with the button that uses its text.</summary>
    private sealed record RowField( string Part, string Initial, string Label, string ActionPart, string Action, bool IsPath = false );
}
