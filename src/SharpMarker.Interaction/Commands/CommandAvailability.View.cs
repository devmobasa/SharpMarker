using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal static partial class CommandAvailability
{
    private static bool IsFindBlocked( string name, CommandContext context )
    {
        return name == CommandNames.FindText && context is { ComposingText: true } or { Gesture: true } or { ButtonsHeld: true } or { Busy: true };
    }

    private static bool IsZoomUnavailable( string name, float zoom ) => name switch
    {
        CommandNames.ResetZoom => zoom <= 1,
        CommandNames.ZoomOut or CommandNames.ToggleZoomLock or CommandNames.RefreshZoomCapture => zoom <= 1,
        _ => false
    };

    /// <summary>The commands that read the live desktop, which a board's solid page covers.</summary>
    private static bool IsLiveDesktopCommand( string name ) => name is CommandNames.RefreshZoomCapture or CommandNames.CopyTextFromScreen or
        CommandNames.ToggleFreeze or CommandNames.ToggleFreezeMonitor;

    /// <summary>The zoom's commands while zoomed or not, the board's reset once it moved, and the desktop's on transparent scenes.</summary>
    private static Availability? View( string name, CommandContext context )
    {
        if ( IsFindBlocked( name, context ) )
        {
            return new( RefusalReason.Busy, BusyText( context ) );
        }

        if ( name == CommandNames.ShowActivity && context.ChromeHidden )
        {
            return new( RefusalReason.ChromeHidden, context.UiText.Activity.NeedsVisibleChrome );
        }

        if ( name == CommandNames.ReplayTour && context.ChromeHidden )
        {
            return new( RefusalReason.ChromeHidden, context.UiText.Refusals.TourNeedsVisibleChrome );
        }

        if ( IsZoomUnavailable( name, context.Zoom ) )
        {
            return new( RefusalReason.NotZoomed, context.UiText.Refusals.OnlyWhileZoomed );
        }

        if ( name == CommandNames.ResetCanvasPosition && !context.BoardMoved )
        {
            return new( RefusalReason.BoardNotMoved, context.UiText.Refusals.TheBoardIsWhereItStarted );
        }

        if ( name == CommandNames.ZoomIn && context.Zoom >= Viewport.MaxZoom )
        {
            return new( RefusalReason.MaxZoom, context.UiText.Refusals.AlreadyAtTheLargestZoom );
        }

        if ( IsLiveDesktopCommand( name ) && !context.Backdrop.IsLive )
        {
            return new( RefusalReason.NotTransparent, context.UiText.Refusals.OnlyOnTheLiveDesktop );
        }

        return null;
    }
}
