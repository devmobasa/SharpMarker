using SharpMarker.Domain;

namespace SharpMarker.Interaction.Boards;

/// <summary>
/// A drag in the boards and pages panel: nothing held; a page or board held by a press, at the point pressed; or that page or board
/// dragged, once the pointer has moved far enough from the press, with the point it is at, what letting go there would do, and the board
/// a page held over it opens. <see cref="After"/> is the only transition, and says besides what the panel does: move the cards to their
/// new places, forget the click before a drag, or browse a board. A pair that does not apply leaves the state as it was, since a throw on
/// the owner thread hides the overlay.
/// </summary>
internal abstract record PanelDrag
{
    /// <summary>How far, in logical pixels, a press moves before it drags.</summary>
    internal const float DragStart = 6;

    internal static readonly PanelDrag None = new Free( );

    /// <summary>The page or board a press holds, dragged or not; none while nothing is held.</summary>
    internal PanelItem? HeldItem => this switch
    {
        Held held => held.Item,
        Dragging dragging => dragging.Item,
        _ => null
    };

    internal PanelDragStep After( PanelDragEvent change ) => (this, change) switch
    {
        (_, PanelDragEvent.Pressed { Item: { } item } pressed ) => new( new Held( item, pressed.At ), MoveCards: this is Dragging ),
        (_, PanelDragEvent.Pressed ) => new( None, MoveCards: this is Dragging ),
        (Held held, PanelDragEvent.Moved moved ) when IsFar( held.At, moved.Point ) => Started( held.Item, moved ),
        (Dragging dragging, PanelDragEvent.Moved moved ) => dragging.Aimed( moved.Point, moved.Aim ),
        (Dragging dragging, PanelDragEvent.WheelMoved wheel ) => dragging.Aimed( wheel.Point, wheel.Aim ),
        (Dragging dragging, PanelDragEvent.AltChanged alt ) => dragging.Aimed( dragging.Point, alt.Aim ),
        (Dragging { Spring: { } spring } dragging, PanelDragEvent.Ticked tick ) when spring.IsDue( tick.Now ) => dragging.Sprung( spring ),
        (Dragging, PanelDragEvent.Released or PanelDragEvent.Cancelled or PanelDragEvent.SessionChanged ) => new( None, MoveCards: true ),
        (Held, PanelDragEvent.Released or PanelDragEvent.Cancelled ) => new( None ),
        _ => new( this )
    };

    private static bool IsFar( Point2 pressed, Point2 point )
    {
        var dx = point.X - pressed.X;
        var dy = point.Y - pressed.Y;

        return dx * dx + dy * dy >= DragStart * DragStart;
    }

    /// <summary>A press moved far enough drags its page or board: a drag is no click, so one before it no longer makes the next a double-click.</summary>
    private static PanelDragStep Started( PanelItem item, PanelDragEvent.Moved moved )
    {
        var started = new Dragging( item, moved.Point, null, null ).Aimed( moved.Point, moved.Aim );

        return started with { ForgetClick = true };
    }

    private sealed record Free : PanelDrag;

    /// <summary>A page or board pressed at <see cref="At"/>, not yet moved far enough to drag.</summary>
    internal sealed record Held( PanelItem Item, Point2 At ) : PanelDrag;

    /// <summary>
    /// A page or board dragged, the pointer at <see cref="Point"/>: <see cref="Drop"/> is what letting go there would do, and
    /// <see cref="Spring"/> the board a page over it opens.
    /// </summary>
    internal sealed record Dragging( PanelItem Item, Point2 Point, PanelDrop? Drop, PanelSpring? Spring ) : PanelDrag
    {
        /// <summary>
        /// Follows the pointer to <paramref name="point"/>: the cards move when what letting go would do changes, and a page over another
        /// board starts that board's spring, which keeps its time while the page stays over it.
        /// </summary>
        internal PanelDragStep Aimed( Point2 point, PanelAim aim )
        {
            var board = aim.Drop is { Target.Pages: false, Board: { } target } ? target : ( BoardId? ) null;
            var spring = board == Spring?.Board ? Spring : SpringOf( board, aim.SpringDue );
            var next = this with { Point = point, Drop = aim.Drop, Spring = spring };

            return new( next, MoveCards: aim.Drop != Drop );
        }

        /// <summary>The spring opens its board once, however long the page stays over it.</summary>
        internal PanelDragStep Sprung( PanelSpring spring ) => new( this with { Spring = spring with { Due = null } }, Browse: spring.Board );

        private static PanelSpring? SpringOf( BoardId? board, long due ) => board is { } target ? new PanelSpring( target, due ) : null;
    }
}

/// <summary>The page or board a press holds: a page as it was listed when pressed, or a board by its id.</summary>
internal readonly record struct PanelItem( Scene? Page, BoardId Board )
{
    internal static PanelItem OfPage( Scene page ) => new( page, default );

    internal static PanelItem OfBoard( BoardId board ) => new( null, board );
}

/// <summary>A page or board dragged onto <paramref name="Target"/>: another board for a page, with whether to copy it there, or a place.</summary>
internal readonly record struct PanelDrop( PanelHit Target, BoardId? Board = null, bool Copy = false, int Edge = 0 );

/// <summary>The board a dragged page is over, opened at <paramref name="Due"/>; none once it has opened.</summary>
internal readonly record struct PanelSpring( BoardId Board, long? Due )
{
    internal bool IsDue( long now ) => Due is { } due && now >= due;
}

/// <summary>What letting a dragged page or board go where the pointer is would do, and when a board it would go on opens if it stays.</summary>
internal readonly record struct PanelAim( PanelDrop? Drop, long SpringDue );

/// <summary>The drag after a change, and what the panel does besides: move the cards, forget the click before the drag, or browse a board.</summary>
internal readonly record struct PanelDragStep( PanelDrag Next, bool MoveCards = false, bool ForgetClick = false, BoardId? Browse = null );

/// <summary>What happens to a drag in the boards and pages panel.</summary>
internal abstract record PanelDragEvent
{
    internal static readonly PanelDragEvent Release = new Released( );

    internal static readonly PanelDragEvent Cancel = new Cancelled( );

    internal static readonly PanelDragEvent SessionChange = new SessionChanged( );

    /// <summary>The primary button went down at <see cref="At"/>, on the page or board <see cref="Item"/>, or on neither.</summary>
    internal sealed record Pressed( PanelItem? Item, Point2 At ) : PanelDragEvent;

    /// <summary>The pointer moved to <see cref="Point"/> with the button held, where letting go would do as <see cref="Aim"/> says.</summary>
    internal sealed record Moved( Point2 Point, PanelAim Aim ) : PanelDragEvent;

    /// <summary>Alt went down or up, so letting go where the pointer is would do as <see cref="Aim"/> says.</summary>
    internal sealed record AltChanged( PanelAim Aim ) : PanelDragEvent;

    /// <summary>The wheel moved a list under the pointer at <see cref="Point"/>, so letting go would do as <see cref="Aim"/> says.</summary>
    internal sealed record WheelMoved( Point2 Point, PanelAim Aim ) : PanelDragEvent;

    /// <summary>The primary button went up.</summary>
    internal sealed record Released : PanelDragEvent;

    /// <summary>Escape during a drag, or the press cancelled, as when the page changes under it or a press outside closes the panel.</summary>
    internal sealed record Cancelled : PanelDragEvent;

    /// <summary>The session changed, so the panel listed its boards and pages again.</summary>
    internal sealed record SessionChanged : PanelDragEvent;

    /// <summary>The owner's clock reached <see cref="Now"/>.</summary>
    internal sealed record Ticked( long Now ) : PanelDragEvent;
}
