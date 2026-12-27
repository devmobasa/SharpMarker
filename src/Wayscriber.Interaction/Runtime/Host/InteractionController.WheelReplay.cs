using Wayscriber.Domain;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Names;
using Wayscriber.Interaction.Presentation;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Interaction.Runtime.Host;

public sealed partial class InteractionController
{
    /// <summary>
    /// Whether a plain wheel frame at <paramref name="position"/> belongs to the desktop window below rather than changing the overlay's
    /// active tool setting. When <see cref="Config.PassthroughConfig.ScrollPassthrough"/> is enabled, plain scrolling over a live,
    /// unfrozen, unzoomed transparent canvas claims the frame even for <see cref="Tool.Text"/>, <see cref="Tool.Redaction"/> and
    /// <see cref="PresentationMode.Highlight"/>; Shift+wheel sizes text and Alt+wheel adjusts stroke width, redaction strength or the
    /// highlight ring radius.
    /// </summary>
    public bool ShouldTakePlainWheel( Point2 position, Modifiers mods )
    {
        if ( !State.Config.Passthrough.ScrollPassthrough || mods != Modifiers.None || _runtime.Held.Tab )
        {
            return false;
        }

        if ( _runtime.Passthrough.LightMode || !ShowsLiveDesktop( null ) || State.Viewport.Frozen is not null || State.Viewport.Zoom != 1 )
        {
            return false;
        }

        if ( State.Surfaces.HasSurfaceWith( SurfaceTraits.Modal ) || _runtime.Playback.Running || PresentationMode == PresentationMode.Spotlight )
        {
            return false;
        }

        return Router.SurfaceAt( position )?.Value == SurfaceNames.Canvas;
    }

    /// <summary>
    /// Whether a claimed plain wheel frame may be replayed to the window below right now. A held gesture or mouse button keeps the
    /// compositor's implicit grab on the overlay, so the frame is dropped instead of replayed or adjusting the stroke width.
    /// </summary>
    public bool CanReplayWheelNow( ) => !HasGesture && !_runtime.Canvas.HasGesture && !Router.ButtonsHeld;
}
