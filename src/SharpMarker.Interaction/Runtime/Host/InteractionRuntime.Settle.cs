using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    /// <summary>
    /// What every entry point runs once its change is made, in this order: a region picker the change removed returns what its end tells the
    /// App, the tour and tips settle, the presentation's freeze follows the view, passthrough settles, surfaces reflow, chrome dodges contact,
    /// Spotlight says whether it can magnify, and the drag-tool badge follows the modifiers, asking for a frame if it changed. Running it again
    /// changes nothing, so a command a key runs may settle before the key's input does. A frame only draws what it settled.
    /// </summary>
    /// <param name="tick">The change was a tick, which moves the dodges along their slides.</param>
    internal Outcome SettleAfterChange( Outcome result, bool tick = false, bool flushHighlightSave = true )
    {
        result = result.Combine( TouchInput.Settle( ) );
        result = RegionPicking.WithEnd( result );
        result = Settled( result, tick, flushHighlightSave );
        SettleLayout( tick );

        return RefreshDragToolHint( Passthrough.WithLeft( result ) );
    }

    /// <summary>
    /// The same step for a change made from outside an input or a command that hands back no outcome, such as a notice told from outside, a
    /// recovery notice shown or the outputs counted again. Effects wait for the next entry point to return them: the tour's and the tips'
    /// in the tour, and an ended passthrough's in passthrough. The font warnings, the layout, Spotlight's notice and the badge settle now.
    /// </summary>
    internal void SettleWithoutOutcome( )
    {
        Styles.ReportFontWarnings( );
        SettleLayout( tick: false );
        UpdateDragToolHint( );
    }

    private void SettleLayout( bool tick )
    {
        Canvas.UpdatePresentationFreeze( );
        Passthrough.SettlePassthrough( );
        ReflowSurfaces( );
        SettleDodges( tick );
        Chrome.SpotlightFeedback( );
    }

    /// <summary>What the tour and the tips did after an input or a command: a save, a tip shown; nothing allocated when nothing.</summary>
    private Outcome Settled( Outcome result, bool tick = false, bool flushHighlightSave = true )
    {
        var settled = Onboarding.Settle( );
        Styles.ReportFontWarnings( );
        result = settled.Handled ? result.Combine( settled ) : result;
        result = PaletteHistory.SaveChangedRecents( result );

        return flushHighlightSave ? StyleView.SavePendingHighlight( result, tick ) : result;
    }

    private void ReflowSurfaces( )
    {
        Decisions.Synchronize( );
        Chrome.CloseStaleProperties( );
        Results.CloseStaleToast( );
        CloseFadedChromeSnapshot( );
        foreach ( var surface in State.Surfaces.Items )
        {
            surface.Reflow( );
        }
    }

    /// <summary>
    /// The picture of a closed panel goes once it has faded out, or once its motion was settled: it draws nothing more, and while it stayed it
    /// counted as a panel holding the toolbar.
    /// </summary>
    private void CloseFadedChromeSnapshot( )
    {
        if ( State.Surfaces.Find<ChromeSnapshotSurface>( ) is { IsTransitioning: false } )
        {
            State.Surfaces.Remove( ChromeSnapshotSurface.SurfaceId );
        }
    }

    /// <summary>
    /// Moves the chrome's dodges for the contact as it is now, holding chrome a press is on where it shows; after every input, tick, command,
    /// reload and resize, once the surfaces are laid out, and again as each frame is built, so chrome is drawn where it is hit and follows
    /// what changed outside them too, such as a notice the fonts found later tell.
    /// </summary>
    internal void SettleDodges( bool tick = false ) => Dodges.Update( State.Surfaces, State.Viewport.Size, DodgeContact,
        Router.ButtonsHeld ? Router.Captured : null, State.Config.Overlay.ControlsDodge, State.Config.Ui.MotionReduced, State.Clock.Timestamp, tick );
}
