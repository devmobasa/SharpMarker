using SharpMarker.Config;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    internal HoldHints HoldHints { get; }

    internal bool ToolbarHoldHints => HoldHints.Shown == HoldHintKind.Toolbar && !Router.AcceptsText && CanRevealHoldHints( );

    internal bool BoardHoldHints => HoldHints.Shown == HoldHintKind.Boards && CanRevealHoldHints( );

    private bool CanRevealHoldHints( ) => State.Config.Overlay.HoldHints && State.ChromeMode == ChromeMode.None &&
        !Canvas.HasGesture && !Router.ButtonsHeld && Text.Active is null &&
        (!Router.AcceptsText || State.Surfaces.Find<BoardsPanelSurface>( ) is not null);
}
