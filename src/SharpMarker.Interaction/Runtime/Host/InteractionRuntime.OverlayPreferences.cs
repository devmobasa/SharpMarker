using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed record SaveOverlayPreferences( OverlayPreferences Preferences ) : Effect;

internal sealed partial class InteractionRuntime
{
    private OverlayPreferences _overlayPreferences = new( );

    /// <summary>What the overlay remembers for a preference, or the configuration's value where it remembers none.</summary>
    internal T Remembered<T>( OverlayPreference<T> preference ) where T : notnull => _overlayPreferences.Get( preference, State.Config );

    internal void ConfigureOverlayPreferences( OverlayPreferences preferences )
    {
        _overlayPreferences = preferences.Reconcile( State.Config );
        State.StatusVisible = _overlayPreferences.Get( OverlayPreference.StatusBar, State.Config );
        State.FloatingBadgeVisible = _overlayPreferences.Get( OverlayPreference.FloatingBadge, State.Config );
        State.ZoomPillVisible = _overlayPreferences.Get( OverlayPreference.ZoomPill, State.Config );
        State.StyleLibrary.PresetToasts = _overlayPreferences.Get( OverlayPreference.ToolbarPresetToasts, State.Config );
        var options = State.Config.Overlay;
        foreach ( var item in StatusBarNames.Items )
        {
            options = item.Write( options, _overlayPreferences.Get( OverlayPreference.StatusItem( item.Item ), State.Config ) );
        }

        State.StatusBarOptions = options with
        {
            StatusBarInteractive = _overlayPreferences.Get( OverlayPreference.StatusInteractive, State.Config ),
            StatusBarPosition = _overlayPreferences.Get( OverlayPreference.StatusPosition, State.Config ),
            ZoomPillOnlyWhenZoomed = _overlayPreferences.Get( OverlayPreference.ZoomOnlyWhenZoomed, State.Config ),
            ZoomPillPosition = _overlayPreferences.Get( OverlayPreference.ZoomPosition, State.Config )
        };

        var hud = HudTimes( State.Config.InputHud );
        var position = _overlayPreferences.Get( OverlayPreference.InputHudPosition, State.Config );
        State.InputHudOptions = position == hud.Position ? hud : hud with { Position = position };
        Canvas.Presentation.Configure( State.Config.ClickHighlight );
        Canvas.Presentation.MotionReduced = State.Config.Ui.MotionReduced;
        Canvas.Presentation.ConfigureLaser( State.Config.Overlay );
        Presenter.ConfigureClicks( _overlayPreferences.Get( OverlayPreference.ClickHighlights, State.Config ) );
        Presenter.ConfigureInputHud( _overlayPreferences.Get( OverlayPreference.InputHud, State.Config ) );
    }

    /// <summary>With reduced motion an input HUD chip shows in full for its display and fade time together, then goes at once.</summary>
    private InputHudConfig HudTimes( InputHudConfig hud )
    {
        if ( !State.Config.Ui.MotionReduced )
        {
            return hud;
        }

        return hud with { DisplayMs = hud.DisplayMs + hud.FadeMs, FadeMs = 0 };
    }

    internal Outcome RememberOverlay<T>( OverlayPreference<T> preference, T value ) where T : notnull
    {
        _overlayPreferences = _overlayPreferences.With( preference, State.Config, value );

        return Outcome.With( new SaveOverlayPreferences( _overlayPreferences ) );
    }

    private Outcome ReconcileOverlayPreferences( )
    {
        var previous = _overlayPreferences;
        ConfigureOverlayPreferences( previous );
        if ( ReferenceEquals( previous, _overlayPreferences ) )
        {
            return Outcome.Ignored;
        }

        return Outcome.With( new SaveOverlayPreferences( _overlayPreferences ) );
    }
}
