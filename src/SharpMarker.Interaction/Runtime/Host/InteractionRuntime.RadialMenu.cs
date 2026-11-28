using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Wayscriber's radial menu: tools, colours and the size around the pointer.</summary>
internal sealed partial class InteractionRuntime
{
    private RadialMenuContext? _radialMenu;

    internal RadialMenuContext RadialMenuView => _radialMenu ??= new( this );

    internal bool RadialMenuOpen => State.Surfaces.Contains( RadialMenuSurface.SurfaceId );

    /// <summary>
    /// Opens the radial menu around a point, or closes it when it is open. A middle press holds it for a flick, so it shows only once
    /// the press stays; a command, the status bar or a click shows it at once.
    /// </summary>
    internal Outcome OpenRadialMenu( Point2 at, bool flick )
    {
        if ( RadialMenuOpen )
        {
            State.Surfaces.Remove( RadialMenuSurface.SurfaceId );

            return Outcome.Consumed;
        }

        // Presenter mode's lock refuses the radial menu's command, so a status segment or a panel does not open it either.
        if ( State.PresenterToolLocked )
        {
            State.Notices.Tell( UiText.Refusals.PresenterModeKeepsTheLaser );

            return Outcome.Consumed;
        }

        return Chrome.OpenContextSurface( new RadialMenuSurface( RadialMenuView, at, flick ) );
    }
}
