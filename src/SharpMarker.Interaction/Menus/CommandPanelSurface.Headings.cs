using SharpMarker.Interaction.Input;
namespace SharpMarker.Interaction.Menus;

internal sealed partial class CommandPanelSurface
{
    private void SkipHeading( KeyEvent key )
    {
        if ( Count == 0 || Available( _focus ) )
        {
            return;
        }

        var backwards = key.Key is KeyCode.ArrowUp or KeyCode.PageUp or KeyCode.End ||
            key.Key == KeyCode.Tab && key.Mods.HasFlag( Modifiers.Shift );

        var direction = backwards ? -1 : 1;
        if ( !MoveToCommand( direction ) )
        {
            MoveToCommand( -direction );
        }
    }

    private bool MoveToCommand( int direction )
    {
        for ( var index = _focus + direction; index >= 0 && index < Count; index += direction )
        {
            if ( Available( index ) )
            {
                _focus = index;

                return true;
            }
        }

        return false;
    }
}
