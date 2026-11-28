using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Commands;

internal sealed partial class ChromeCommands
{
    /// <summary>Opens the palette with words already typed, for a search that began somewhere else.</summary>
    internal Outcome OpenPaletteSearching( string query )
    {
        var palette = new CommandPanelSurface( _owner.Palette, SurfaceNames.Palette, _owner.Held.Pointer );
        palette.Query( query );

        return OpenContextSurface( palette );
    }

    internal Outcome OpenPaletteStep( string command )
    {
        var palette = new CommandPanelSurface( _owner.Palette, SurfaceNames.Palette, _owner.Held.Pointer );
        palette.EnterStep( command );

        return OpenContextSurface( palette );
    }

    /// <summary>
    /// Asks, over the palette, for a new shortcut for a command. Not while a button is down: the palette's press would end over the panel,
    /// running its row, and keep the keys until it did.
    /// </summary>
    internal Outcome EditShortcut( CommandDef command )
    {
        if ( Router.ButtonsHeld )
        {
            State.Notices.Tell( _owner.UiText.Shortcuts.FinishPointer );

            return Outcome.Consumed;
        }

        State.Surfaces.Remove( ShortcutCaptureSurface.SurfaceId );
        State.Surfaces.Push( new ShortcutCaptureSurface( _owner.Panels, command ) );

        return Outcome.Consumed;
    }
}
