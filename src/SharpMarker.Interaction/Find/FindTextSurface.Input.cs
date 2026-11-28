using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Find;

internal sealed partial class FindTextSurface
{
    private Outcome Key( KeyEvent key )
    {
        if ( key.Key == KeyCode.Escape )
        {
            if ( _preedit.Length > 0 )
            {
                _preedit = "";
                _candidate = null;

                return Outcome.Consumed;
            }

            return Close( );
        }

        if ( app.IsFindKey( key ) )
        {
            FocusQuery( );

            return Outcome.Consumed;
        }

        if ( key.Key == KeyCode.Tab )
        {
            FocusNextControl( key.Mods.HasFlag( Modifiers.Shift ) );
            KeyboardFocusVersion++;

            return Outcome.Consumed;
        }

        if ( _preedit.Length > 0 )
        {
            return Outcome.Consumed;
        }

        if ( key.Key == KeyCode.Enter )
        {
            return Enter( key.Mods.HasFlag( Modifiers.Shift ) );
        }

        if ( _focus != FindControl.Query )
        {
            return key.Key == KeyCode.Space ? Activate( _focus ) : Outcome.Consumed;
        }

        return Edit( key );
    }

    private void FocusNextControl( bool previous )
    {
        var step = previous ? ControlCount - 1 : 1;
        _focus = ( FindControl ) ((( int ) _focus + step) % ControlCount);
        ClearComposition( );
    }

    private Outcome Enter( bool previous )
    {
        if ( _focus != FindControl.Query )
        {
            return Activate( _focus );
        }

        return Navigate( previous ? -1 : 1 );
    }

    private Outcome Edit( KeyEvent key )
    {
        var ctrl = key.Mods.HasFlag( Modifiers.Ctrl );
        var shift = key.Mods.HasFlag( Modifiers.Shift );
        switch ( key.Key )
        {
            case KeyCode.ArrowUp:
                return Navigate( -1 );
            case KeyCode.ArrowDown:
                return Navigate( 1 );
            case KeyCode.A when ctrl:
                _editor.Select( 0, _editor.Text.Length );

                return Outcome.Consumed;
            case KeyCode.ArrowLeft:
                _editor.Move( _editor.Previous( _editor.Caret ), shift );

                return Outcome.Consumed;
            case KeyCode.ArrowRight:
                _editor.Move( _editor.Next( _editor.Caret ), shift );

                return Outcome.Consumed;
            case KeyCode.Home:
                _editor.Move( 0, shift );

                return Outcome.Consumed;
            case KeyCode.End:
                _editor.Move( _editor.Text.Length, shift );

                return Outcome.Consumed;
            case KeyCode.Backspace or KeyCode.Delete:
                _editor.Delete( key.Key == KeyCode.Backspace, ctrl );

                break;
            case KeyCode.Z when ctrl:
                _editor.Undo( shift );

                break;
            default:
                if ( key.Mods is not (Modifiers.None or Modifiers.Shift) )
                {
                    return Outcome.Consumed;
                }

                if ( key.Text.Length == 0 )
                {
                    return Outcome.Consumed;
                }

                _editor.Replace( SingleLine( key.Text ) );

                break;
        }

        return QueryChanged( );
    }

    private Outcome Navigate( int direction )
    {
        _due = null;
        app.Refresh( _editor.Text, _allBoards );

        return app.Move( direction );
    }

    private Outcome Pointer( PointerButton button )
    {
        var control = ControlAt( button.Position );
        if ( button.Pressed )
        {
            var finished = app.FinishText( );
            _focused = true;
            _focus = control;
            if ( control != FindControl.Query )
            {
                ClearComposition( );
            }

            _pressed = control;
            KeyboardFocusVersion++;

            if ( control == FindControl.Query )
            {
                PlaceCaret( button.Position, button.Mods.HasFlag( Modifiers.Shift ) );
            }

            return finished.Combine( Outcome.Consumed );
        }

        var pressed = _pressed;
        _pressed = null;

        var result = pressed == control ? Activate( control ) : Outcome.Consumed;
        _focus = FindControl.Query;

        return result;
    }

    private Outcome Activate( FindControl control )
    {
        switch ( control )
        {
            case FindControl.Previous:
                return Navigate( -1 );
            case FindControl.Next:
                return Navigate( 1 );
            case FindControl.Scope:
                _allBoards = !_allBoards;
                _due = null;
                app.Refresh( _editor.Text, _allBoards );

                return app.Move( 0 );
            case FindControl.Close:
                return Close( );
            default:
                return Outcome.Consumed;
        }
    }
}
