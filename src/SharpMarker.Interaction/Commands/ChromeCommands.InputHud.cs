using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ChromeCommands
{
    /// <summary>Clockwise around the output from the bottom centre, the order Next Input HUD position steps through.</summary>
    private static readonly InputHudPosition[] HudPlaces =
    [
        InputHudPosition.BottomCenter, InputHudPosition.BottomLeft, InputHudPosition.TopLeft, InputHudPosition.TopCenter,
        InputHudPosition.TopRight, InputHudPosition.BottomRight
    ];

    /// <summary>The input HUD on or off, remembered against its authored default.</summary>
    private Outcome ToggleInputHud( )
    {
        _owner.Presenter.ChoseHud( );
        _owner.InputHud.On = !_owner.InputHud.On;
        State.Notices.Tell( _owner.InputHud.On ? _owner.UiText.ChromeNotices.InputHUDOn : _owner.UiText.ChromeNotices.InputHUDOff );

        return _owner.RememberOverlay( OverlayPreference.InputHud, _owner.InputHud.On );
    }

    private static InputHudPosition NextHudPlace( InputHudPosition position ) =>
        HudPlaces[(Array.IndexOf( HudPlaces, position ) + 1) % HudPlaces.Length];

    /// <summary>
    /// Moves the input HUD's chips, at once if they show, remembered against the authored position as the status bar's corner is. The HUD
    /// stays on or off as it was; <paramref name="announce"/> names the new place in a notice, which the popup's grid does not need.
    /// </summary>
    internal Outcome PlaceInputHud( InputHudPosition position, bool announce )
    {
        State.InputHudOptions = State.InputHudOptions with { Position = position };
        if ( announce )
        {
            State.Notices.Tell( _owner.UiText.ChromeNotices.InputHudPlace( _owner.UiText.Popup.HudPlace( position ) ) );
        }

        return _owner.RememberOverlay( OverlayPreference.InputHudPosition, position );
    }
}
