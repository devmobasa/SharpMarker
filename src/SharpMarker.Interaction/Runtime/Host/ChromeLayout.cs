using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// Where the chrome that panels keep clear of is laid out now, and the area it leaves free: the one answer every panel, popup, picker,
/// prompt and card is placed in. The toolbar is refreshed before its bounds are read, since it may build after the chrome that avoids it;
/// the free area keeps clear of it, of the status line and of the delivery, toast or zoom band.
/// </summary>
internal sealed partial class ChromeLayout( InteractionRuntime owner )
{
    private const float ChromeGap = 8;

    private const int PanChromeBands = 3;

    private AppState State => owner.State;

    /// <summary>The toolbar's bounds once a change since it last built is laid out.</summary>
    internal Rect2 ToolbarBounds
    {
        get
        {
            owner.Toolbar.Refresh( );

            return owner.Toolbar.ScreenBounds;
        }
    }

    /// <summary>The toolbar where it is drawn, slid aside while it dodges a stroke.</summary>
    internal Rect2 DrawnToolbarBounds => ToolbarBounds.Translate( owner.Toolbar.Shift );

    /// <summary>The area panels are placed in, clear of the toolbar where it rests.</summary>
    internal Rect2 FreeArea => FreeOf( ToolbarBounds );

    /// <summary>The free area for presentation chrome, clear of the toolbar where it is drawn while dodging.</summary>
    internal Rect2 FloatingFreeArea => FreeOf( DrawnToolbarBounds );

    internal Rect2? StatusLayoutBounds
    {
        get
        {
            var items = State.Surfaces.Items;
            for ( var index = 0; index < items.Count; index++ )
            {
                if ( items[index] is StatusBarSurface status )
                {
                    return status.LayoutBounds;
                }
            }

            return null;
        }
    }

    /// <summary>The band a delivery chip or a notice's toast takes, or else the zoom pill's while the status chrome shows.</summary>
    internal Rect2? StatusBandBounds
    {
        get
        {
            Rect2? occupied = null;
            var items = State.Surfaces.Items;
            for ( var index = 0; index < items.Count; index++ )
            {
                var surfaceBounds = items[index] switch
                {
                    DeliverySurface delivery => delivery.LayoutBounds,
                    NoticeToastSurface toast => toast.Resting,
                    _ => null
                };

                if ( surfaceBounds is { } boundsHere )
                {
                    occupied = occupied is { } previous ? previous.Union( boundsHere ) : boundsHere;
                }
            }

            if ( occupied is not null || State.ChromeHidesStatus )
            {
                return occupied;
            }

            for ( var index = 0; index < items.Count; index++ )
            {
                if ( items[index] is ZoomPillSurface zoom )
                {
                    return zoom.Resting;
                }
            }

            return null;
        }
    }

    private Rect2 FreeOf( Rect2 toolbar )
    {
        if ( State.Surfaces.Find<ZoomPillSurface>( ) is { PanControlsShown: true } )
        {
            return FreeWithPanPill( toolbar );
        }

        var size = State.Viewport.Size;
        var free = PanelPlacement.FreeArea( size, toolbar, StatusLayoutBounds );
        if ( StatusBandBounds is not { } band )
        {
            return free;
        }

        if ( band.Center.Y < size.Height / 2 )
        {
            return new( free.Left, MathF.Min( free.Bottom, MathF.Max( free.Top, band.Bottom + ChromeGap ) ), free.Right, free.Bottom );
        }

        return new( free.Left, free.Top, free.Right, MathF.Max( free.Top, MathF.Min( free.Bottom, band.Top - ChromeGap ) ) );
    }

    /// <summary>A wider pill can stack above a bottom toolbar and status line. Choose the largest gap across all three bands together.</summary>
    private Rect2 FreeWithPanPill( Rect2 toolbar )
    {
        var free = PanelPlacement.FreeArea( State.Viewport.Size, null );
        Span<Rect2> bands = stackalloc Rect2[PanChromeBands];
        var count = 0;
        if ( !toolbar.IsEmpty )
        {
            bands[count++] = toolbar;
        }

        if ( StatusLayoutBounds is { } status )
        {
            bands[count++] = status;
        }

        if ( StatusBandBounds is { } pill )
        {
            bands[count++] = pill;
        }

        bands = bands[..count];
        bands.Sort( static ( a, b ) => a.Top.CompareTo( b.Top ) );
        var best = new Rect2( free.Left, free.Top, free.Right, free.Top );
        var top = free.Top;
        foreach ( var band in bands )
        {
            var bottom = Math.Clamp( band.Top - ChromeGap, top, free.Bottom );
            if ( bottom - top >= best.Height )
            {
                best = new( free.Left, top, free.Right, bottom );
            }

            top = Math.Clamp( band.Bottom + ChromeGap, top, free.Bottom );
        }

        if ( free.Bottom - top >= best.Height )
        {
            best = new( free.Left, top, free.Right, free.Bottom );
        }

        return best;
    }
}
