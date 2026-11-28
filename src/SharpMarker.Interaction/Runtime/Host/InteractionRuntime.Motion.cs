namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    internal bool IsTransitioning
    {
        get
        {
            var surfaces = State.Surfaces.Items;
            for ( var index = 0; index < surfaces.Count; index++ )
            {
                if ( surfaces[index].IsTransitioning )
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>
    /// The desktop's light or dark scheme, accent and reduced motion, as the portal reports them. Only those fields change: unlike a
    /// configuration reload, nothing under way is cancelled and the toolbar stays where it was moved. False when nothing changed.
    /// </summary>
    internal bool ApplyDesktopAppearance( bool light, string? accent, bool reducedMotion )
    {
        var ui = State.Config.Ui with { DesktopLight = light, DesktopAccent = accent, DesktopReducedMotion = reducedMotion };
        if ( ui == State.Config.Ui )
        {
            return false;
        }

        State.Config = State.Config with { Ui = ui };
        Playback.RefreshReplaySettings( );
        if ( ui.MotionReduced )
        {
            SettleVisualTransitions( );
        }

        ReflowSurfaces( );

        return true;
    }

    /// <summary>Sampling asks for a clean shown frame. This ends only visual motion, leaving the committed page and input alone.</summary>
    internal void SettleVisualTransitions( )
    {
        var surfaces = State.Surfaces.Items;
        for ( var index = 0; index < surfaces.Count; index++ )
        {
            surfaces[index].SettleMotion( );
        }
    }
}
