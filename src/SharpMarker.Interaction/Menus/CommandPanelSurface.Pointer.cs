using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Menus;

internal sealed partial class CommandPanelSurface
{
    private Outcome LeavePointer( )
    {
        _hover = null;

        // As when the pointer moves off the rows, only a preview it or the wheel scheduled ends; a font preview a key scheduled still applies.
        Preview( StepPreviewEvent.PointerAway );

        return Outcome.Consumed;
    }

    private void MovePointer( PointerMoved motion )
    {
        // The pointer moves the one current row, so a list never shows a hovered row and a focused row at once.
        _hover = HitRow( motion.Position, Drawn );
        if ( _hover is { } row && Available( row ) )
        {
            _focus = row;
        }

        _keyboard = false;
        if ( _hover is not null )
        {
            FocusPreview( PreviewSource.Pointer );
        }
        else
        {
            // Only a preview the pointer or the wheel scheduled ends when it leaves the rows; a font preview a key scheduled still applies.
            Preview( StepPreviewEvent.PointerAway );
        }
    }

    private void ScrollRows( Scrolled scroll )
    {
        _scroll = Math.Clamp( _scroll - _wheel.Take( scroll ), 0, LastOffset );
        var visible = Enumerable
            .Range( _scroll, Math.Min( VisibleRows, Count - _scroll ) )
            .Where( IsShownCommand )
            .ToArray( );

        var moved = false;
        if ( visible.Length > 0 && !visible.Contains( _focus ) )
        {
            _focus = visible.MinBy( row => Math.Abs( row - _focus ) );
            KeyboardFocusVersion++;
            moved = true;
        }

        PrepareVisiblePreviews( );

        // The row the wheel brought into focus is previewed as a hovered one is, replacing the preview of the row scrolled away.
        if ( moved )
        {
            FocusPreview( PreviewSource.Wheel );
        }
    }

    private Outcome HandlePointerButton( PointerButton button )
    {
        if ( button is { Pressed: true, Button: MouseButton.Left } && HelpSearchBounds is { } search && search.Contains( button.Position ) )
        {
            return SearchThePalette( "" );
        }

        if ( button.Pressed && PaletteSearchField.IsOnClearButton( DrawnHeader, button.Position, ShowsClearButton ) )
        {
            Query( "" );

            return Outcome.Consumed;
        }

        // A click is judged where the panel was when it began, so a landing panel cannot slide another row under the release.
        if ( button.Pressed )
        {
            _pressedDrawn = Drawn;
        }

        var hit = HitRow( button.Position, _pressedDrawn ?? Drawn );
        if ( button.Pressed )
        {
            _pressed = hit is { } candidate && Available( candidate ) ? hit : null;
            if ( hit is { } row && Available( row ) )
            {
                KeyboardFocusVersion++;
                _focus = row;
            }

            return Outcome.Consumed;
        }

        var pressed = _pressed;
        _pressed = null;
        _pressedDrawn = null;

        return hit is not null && hit == pressed ? Activate( ) : Outcome.Consumed;
    }
}
