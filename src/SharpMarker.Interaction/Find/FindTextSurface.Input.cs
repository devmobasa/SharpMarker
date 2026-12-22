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
            if ( _query.IsComposing )
            {
                _query.DropComposition( );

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

        if ( _query.IsComposing )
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
        _query.DropComposition( );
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
        if ( key.Key is KeyCode.ArrowUp or KeyCode.ArrowDown )
        {
            return Navigate( key.Key == KeyCode.ArrowUp ? -1 : 1 );
        }

        return FieldInput.Key( key ) is { } edit && _query.Apply( edit ) ? QueryChanged( ) : Outcome.Consumed;
    }

    private Outcome Navigate( int direction )
    {
        _due = null;
        app.Refresh( _query.Text, _allBoards );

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
                _query.DropComposition( );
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
                app.Refresh( _query.Text, _allBoards );

                return app.Move( 0 );
            case FindControl.Close:
                return Close( );
            default:
                return Outcome.Consumed;
        }
    }
}
