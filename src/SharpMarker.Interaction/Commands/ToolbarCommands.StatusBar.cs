using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ToolbarCommands
{
    private Outcome StatusBarPreference( string command )
    {
        var options = State.StatusBarOptions;
        if ( command == StatusBarNames.InteractiveCommand )
        {
            var value = !options.StatusBarInteractive;
            State.StatusBarOptions = options with { StatusBarInteractive = value };

            return _owner.RememberOverlay( OverlayPreference.StatusInteractive, value );
        }

        if ( command.StartsWith( StatusBarNames.PositionPrefix, StringComparison.Ordinal ) &&
             Enum.TryParse<BadgePosition>( command[StatusBarNames.PositionPrefix.Length..], out var position ) && Enum.IsDefined( position ) )
        {
            State.StatusBarOptions = options with { StatusBarPosition = position };

            return _owner.RememberOverlay( OverlayPreference.StatusPosition, position );
        }

        var item = StatusBarNames.Items.FirstOrDefault( option => command == StatusBarNames.ItemPrefix + option.Id );
        if ( item is null )
        {
            return Outcome.Ignored;
        }

        var shown = !item.Read( options );
        State.StatusBarOptions = item.Write( options, shown );

        return _owner.RememberOverlay( OverlayPreference.StatusItem( item.Item ), shown );
    }
}
