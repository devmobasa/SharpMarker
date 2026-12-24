using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal static partial class CommandAvailability
{
    private static Availability? Output( string name, CommandContext context )
    {
        if ( context.ConnectedOutputCount <= 1 &&
             name is PaletteCommandNames.MultiMonitor or PaletteCommandNames.UseSeveralMonitors or PaletteCommandNames.PagePerMonitor )
        {
            return new( RefusalReason.InvalidValue, context.UiText.CommandPanel.MonitorSwitches[MonitorSwitchTextKey.NeedsASecondMonitor] );
        }

        return name is CommandNames.FocusNextOutput or CommandNames.FocusPrevOutput ? OutputMove( context ) : null;
    }

    private static Availability OutputMove( CommandContext context )
    {
        if ( !context.MultiMonitor )
        {
            return new( RefusalReason.InvalidValue, context.UiText.Refusals.MovingBetweenMonitorsIsDisabledInSettings );
        }

        if ( context.Review )
        {
            return new( RefusalReason.ReviewOpen, context.UiText.Refusals.CloseReviewBeforeMovingToAnotherMonitor );
        }

        if ( IsHeldByItsDesktop( context ) )
        {
            return new( RefusalReason.Busy, context.UiText.Refusals.GoLiveAndResetZoomBeforeMovingMonitor );
        }

        if ( context.OutputMoveBusy )
        {
            return new( RefusalReason.Busy, context.UiText.Refusals.FinishTheCurrentOperationBeforeMovingToAnotherMonitor );
        }

        if ( context.OutputCount <= 1 )
        {
            return new( RefusalReason.InvalidValue, context.UiText.Refusals.NoOtherMonitorIsConnected );
        }

        if ( !context.OutputMoveSupported )
        {
            return new( RefusalReason.InvalidValue, context.UiText.Refusals.MovingBetweenMonitorsNeedsALayerShellOrFullscreen );
        }

        return Availability.Yes;
    }

    /// <summary>
    /// A zoom or freeze holds the overlay on its output's desktop. Across several monitors the toolbar moves within the showing instead,
    /// ending a zoom or a freeze of its own monitor as a click on another monitor does, and taking a freeze of every monitor along.
    /// </summary>
    private static bool IsHeldByItsDesktop( CommandContext context ) => (context.Frozen || context.Zoom != 1) && context.ViewCount <= 1;
}
