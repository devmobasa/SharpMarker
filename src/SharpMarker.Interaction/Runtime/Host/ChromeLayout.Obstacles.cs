using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>What the floating chrome, the pills and a notice's toast keep clear of, read from the chrome laid out now.</summary>
internal sealed partial class ChromeLayout
{
    /// <summary>The floating chrome's current drawn geometry, refreshed before the dependent badge chooses its position.</summary>
    internal IReadOnlyList<Rect2> FloatingObstacles => FloatingBounds( shifted: true );

    internal IReadOnlyList<Rect2> RestingObstacles => FloatingBounds( shifted: false );

    /// <summary>What a floating piece keeps clear of besides itself.</summary>
    internal IReadOnlyList<Rect2> RestingObstaclesBesides( ISurface surface ) => FloatingBounds( shifted: false, surface );

    private IReadOnlyList<Rect2> FloatingBounds( bool shifted, ISurface? except = null )
    {
        var obstacles = new List<Rect2>( );
        foreach ( var surface in State.Surfaces.Items )
        {
            if ( surface != except && FloatingResting( surface ) is { IsEmpty: false } bounds )
            {
                obstacles.Add( (shifted ? bounds.Translate( surface.Shift ) : bounds).Inflate( 8 ) );
            }
        }

        return obstacles;
    }

    /// <summary>Where a piece of floating chrome rests; none for other surfaces, and none for the badge, which keeps clear of the rest.</summary>
    private Rect2? FloatingResting( ISurface surface ) => surface switch
    {
        BoardBadgeSurface => null,
        ToolbarSurface => ToolbarBounds,
        PresenterTimerSurface timer => timer.Resting,
        StatusBarSurface status => status.LayoutBounds,
        IDodging floating => floating.Resting,
        _ => null
    };

    /// <summary>
    /// Fills <paramref name="obstacles"/> with what a notice's toast must not slide onto while it dodges a stroke: the other floating chrome
    /// where it is drawn, and a delivery chip or the recovery notice, which stand above the toast and would take the presses of a button slid
    /// under them. The badge keeps clear of the toast in turn, so it is left out. The list is filled in place, as the dodge reads it on every
    /// frame of a stroke.
    /// </summary>
    internal void FillToastObstacles( ISurface toast, List<Rect2> obstacles )
    {
        obstacles.Clear( );
        var items = State.Surfaces.Items;
        for ( var index = 0; index < items.Count; index++ )
        {
            if ( ToastObstacle( items[index], toast ) is { IsEmpty: false } drawn )
            {
                obstacles.Add( drawn );
            }
        }
    }

    /// <summary>
    /// Fills <paramref name="obstacles"/> with what a notice's toast must not rest on: a delivery chip, the recovery notice and the toolbar,
    /// none of which moves for it. The status line, the input HUD and the badge keep clear of the toast themselves. Chrome placed in the area
    /// the status line leaves, such as the tour card and the shortcut tip near the top, is left out too: the status line keeps clear of the
    /// toast, so resting clear of them would make each placement wait on the other.
    /// </summary>
    internal void FillToastRestingObstacles( List<Rect2> obstacles )
    {
        obstacles.Clear( );
        var items = State.Surfaces.Items;
        for ( var index = 0; index < items.Count; index++ )
        {
            if ( RestingToastObstacle( items[index] ) is { IsEmpty: false } bounds )
            {
                obstacles.Add( bounds );
            }
        }
    }

    private Rect2? ToastObstacle( ISurface surface, ISurface toast ) => surface switch
    {
        DeliverySurface or DecisionCardSurface => RestingToastObstacle( surface ),
        _ when ReferenceEquals( surface, toast ) => null,
        _ => FloatingResting( surface )?.Translate( surface.Shift )
    };

    private Rect2? RestingToastObstacle( ISurface surface ) => surface switch
    {
        DeliverySurface delivery => delivery.LayoutBounds,
        DecisionCardSurface recovery => recovery.LayoutBounds.Translate( recovery.Shift ),
        ToolbarSurface => ToolbarBounds,
        _ => null
    };

    /// <summary>What the status line or the zoom pill keeps clear of: the other of them and the toolbar, where each is drawn.</summary>
    internal IReadOnlyList<Rect2> PillObstacles( ISurface subject, List<Rect2> obstacles )
    {
        obstacles.Clear( );
        var items = State.Surfaces.Items;
        for ( var index = 0; index < items.Count; index++ )
        {
            var surface = items[index];
            if ( ReferenceEquals( subject, surface ) || surface is not (StatusBarSurface or ZoomPillSurface or ToolbarSurface) )
            {
                continue;
            }

            if ( FloatingResting( surface ) is { } bounds )
            {
                var drawn = bounds
                    .Translate( surface.Shift )
                    .Inflate( ChromeGap );

                obstacles.Add( drawn );
            }
        }

        return obstacles;
    }
}
