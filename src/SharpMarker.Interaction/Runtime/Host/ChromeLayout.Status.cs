using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Which status chrome is laid out now: the status line, the band at its end and the corner badge, which the chrome around them places by.</summary>
internal sealed partial class ChromeLayout
{
    /// <summary>A delivery chip or a notice's toast holds the status band's right end.</summary>
    internal bool StatusBandBusy => AnySurface( static surface => surface is DeliverySurface or NoticeToastSurface );

    /// <summary>The status line is on and the review screen, which has its own, is not open.</summary>
    internal bool StatusBarAvailable => State.StatusBarShown && !AnySurface( static surface => surface is ReviewSurface );

    private bool StatusShown => StatusBarAvailable && StatusLayoutBounds is not null;

    internal bool FloatingBadgeShown => State.FloatingBadgeVisible && (!StatusShown || State.Config.Overlay.FloatingBadgeAlways) && CornerFree;

    /// <summary>
    /// While the zoom pill is hidden, a zoom above 100% shows in the status line, or here in the corner badge when the status line is hidden,
    /// as Wayscriber hands its zoom chip's readout on.
    /// </summary>
    internal bool ZoomInBadge => !State.ZoomPillVisible && State.Viewport.Zoom > 1 && !StatusShown && CornerFree;

    /// <summary>The corner badge shows the board and page, the zoom while the pill is hidden, or both.</summary>
    internal bool CornerBadgeShown => FloatingBadgeShown || ZoomInBadge;

    /// <summary>Modes that hide the status line, the review screen and the screen eyedropper keep the corner badge away.</summary>
    private bool CornerFree => !State.ChromeHidesStatus && !AnySurface( static surface => KeepsCornerBadgeAway( surface ) );

    private static bool KeepsCornerBadgeAway( ISurface surface ) => surface is ReviewSurface || surface.Id.Value == SurfaceNames.Eyedropper;

    /// <summary>Checked on every frame and pointer move, so it indexes the stack instead of enumerating it.</summary>
    private bool AnySurface( Func<ISurface, bool> match )
    {
        var items = State.Surfaces.Items;
        for ( var index = 0; index < items.Count; index++ )
        {
            if ( match( items[index] ) )
            {
                return true;
            }
        }

        return false;
    }
}
