using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Boards;

/// <summary>
/// Dragging in the boards and pages panel, as on Wayscriber's board picker: a page onto another board moves it there, or copies it with Alt
/// held as it is let go, and a page among its board's pages or a board among the boards listed beside it, the pinned or the others, takes the
/// place of the one it is let go on. A press becomes a drag once the pointer moves a little, so a click still opens; the footer says what
/// letting go would do, the item dims and its target lights, following the pointer, the wheel and Alt. Escape, or letting go anywhere else,
/// leaves everything as it was, and other keys, typed text and the secondary button wait until it ends. While a filter is typed, pages only
/// go to other boards, as the order of what it hides is not shown. The item is held by its id, so it is the one dragged even if the lists
/// change under the press.
/// </summary>
internal sealed partial class BoardsPanelSurface
{
    private const double SpringLoadMs = 600;

    private const float CardEdgeFraction = 0.25f;

    /// <summary>The page or board a press holds, and where it is dragged; <see cref="Change"/> is its only writer.</summary>
    private PanelDrag _drag = PanelDrag.None;

    private bool IsDragging => _drag is PanelDrag.Dragging;

    /// <summary>What the dragged page or board would be let go on now; none while nothing is dragged.</summary>
    private PanelDrop? DragDrop => (_drag as PanelDrag.Dragging)?.Drop;

    private Point2 DragPoint => _drag is PanelDrag.Dragging dragging ? dragging.Point : default;

    /// <summary>When the board a dragged page is over opens.</summary>
    private long? SpringDue => (_drag as PanelDrag.Dragging)?.Spring?.Due;

    /// <summary>Takes a change of the drag, then moves the cards, forgets the click before a drag or browses a board, as the change says.</summary>
    private void Change( PanelDragEvent change )
    {
        var step = _drag.After( change );
        _drag = step.Next;
        if ( step.MoveCards )
        {
            StartCardMotion( );
        }

        if ( step.ForgetClick )
        {
            _clicks.Forget( );
        }

        if ( step.Browse is { } board )
        {
            Browse( board );
        }
    }

    /// <summary>
    /// Holds the page or board under a press, if it is one, rather than + New page, New board or a ⋯ button. A page is held as listed: the
    /// listing is taken from the document at the start of every input, so the page listed is the document's own.
    /// </summary>
    private void Hold( PanelHit? hit, Point2 point )
    {
        PanelItem? item = hit switch
        {
            { Menu: false, Pages: true } card when card.Item < _pages.Length => PanelItem.OfPage( _pages[card.Item] ),
            { Menu: false, Pages: false } row when row.Item < _boards.Length => PanelItem.OfBoard( _boards[row.Item].Id ),
            _ => null
        };

        Change( new PanelDragEvent.Pressed( item, point ) );
    }

    /// <summary>Where the held page or board is listed now, or none when it is no longer there.</summary>
    private PanelHit? Where( PanelItem item )
    {
        if ( item.Page is { } page )
        {
            return _app.Document.Scenes.Any( scene => scene.Id == page.Id ) ? new( true, PageIndex( page.Id ) ) : null;
        }

        var row = BoardIndex( item.Board );

        return row >= 0 ? new( false, row ) : null;
    }

    /// <summary>A page or board pressed and then moved far enough is dragged, its target followed as the pointer goes.</summary>
    private void Drag( PointerMoved motion )
    {
        if ( !motion.Held.HasFlag( PointerButtons.Left ) || _drag.HeldItem is not { } item || Where( item ) is not { } held )
        {
            return;
        }

        var aim = AimAt( item, held, motion.Position, motion.Mods.HasFlag( Modifiers.Alt ) );
        Change( new PanelDragEvent.Moved( motion.Position, aim ) );
    }

    /// <summary>What letting <paramref name="item"/> go at <paramref name="point"/> would do, and when a board it would go on would open.</summary>
    private PanelAim AimAt( PanelItem item, PanelHit held, Point2 point, bool copy ) =>
        new( DropAt( item, held, point, copy ), _app.Clock.After( TimeSpan.FromMilliseconds( SpringLoadMs ) ) );

    /// <summary>
    /// Escape abandons the drag. Pressing, releasing or canceling Alt updates the pending drop action.
    /// Other keys wait, so the lists stay as the drag found them.
    /// </summary>
    private Outcome DragKey( InputEvent input, PanelDrag.Dragging dragging )
    {
        if ( input is KeyEvent { Pressed: true, Key: KeyCode.Escape } )
        {
            _pressed = null;
            Change( PanelDragEvent.Cancel );
        }
        else if ( input is KeyHoldCanceled or KeyEvent { Key: AltKeys.Left or AltKeys.Right } && Where( dragging.Item ) is { } held )
        {
            Change( new PanelDragEvent.AltChanged( AimAt( dragging.Item, held, dragging.Point, _app.AltHeld ) ) );
        }

        return Outcome.Consumed;
    }

    /// <summary>What <paramref name="item"/>, listed at <paramref name="held"/>, would be let go on at <paramref name="point"/>, if anything.</summary>
    private PanelDrop? DropAt( PanelItem item, PanelHit held, Point2 point, bool copy )
    {
        var hit = Hit( point );
        if ( item.Page is { } page )
        {
            return hit switch
            {
                { Pages: false } onto when onto.Item < _boards.Length && _boards[onto.Item].Id != page.Board => new( onto with { Menu = false },
                    _boards[onto.Item].Id, copy ),
                { Pages: true } card when !Filtering && card.Item < _pages.Length && _pages[card.Item].Id != page.Id =>
                    new( card with { Menu = false }, page.Board != _board || copy ? _board : null, copy, DropEdge( card.Item, point ) ),
                _ => null
            };
        }

        return hit is { Pages: false } row &&
               !Filtering &&
               row.Item < _boards.Length &&
               row.Item != held.Item &&
               _boards[row.Item].Pinned == _boards[held.Item].Pinned
            ? new( row with { Menu = false } )
            : null;
    }

    private int DropEdge( int item, Point2 point )
    {
        var bounds = Layout.CardAt( item, _cardOffset );
        if ( bounds is not { } card )
        {
            return 0;
        }

        if ( point.X < card.Left + card.Width * CardEdgeFraction )
        {
            return -1;
        }

        return point.X > card.Right - card.Width * CardEdgeFraction ? 1 : 0;
    }

    private Outcome SpringLoad( long now )
    {
        TickCardMotion( now );
        TickPanelMotion( now );
        Change( new PanelDragEvent.Ticked( now ) );

        return Outcome.Ignored;
    }

    /// <summary>Lets go of the dragged page or board at <paramref name="point"/>: it goes where it was let go, or nowhere.</summary>
    private Outcome Drop( PanelDrag.Dragging dragging, Point2 point, bool copy )
    {
        // Letting go does what the footer said: copying or moving as shown, whatever the button's own modifiers say, as an Alt key held
        // across a change of keyboard focus is known to the one and not the other.
        var item = dragging.Item;
        var copies = dragging.Drop is { Board: not null } shown ? shown.Copy : copy;
        var held = Where( item );
        var drop = held is { } listed ? DropAt( item, listed, point, copies ) : null;
        Change( PanelDragEvent.Release );
        if ( held is not { } source || drop is not { } target )
        {
            return Outcome.Consumed;
        }

        var (command, value) = Dropped( item, source, target );
        var outcome = _app.Run( command, value );
        if ( target.Board is null )
        {
            // A page or board put in another place keeps the focus, wherever the wheel took it during the drag.
            Refresh( );
            if ( Place( item ) is var place and >= 0 )
            {
                Focus( item.Page is not null, place );
                Reveal( );
            }
        }

        return outcome;
    }

    /// <summary>Where <paramref name="item"/> is listed now, or -1.</summary>
    private int Place( PanelItem item ) => item.Page is { } page ? PageIndex( page.Id ) : BoardIndex( item.Board );

    /// <summary>The command, and its value, that lets <paramref name="item"/>, listed at <paramref name="held"/>, go on <paramref name="drop"/>.</summary>
    private (string Command, object Value) Dropped( PanelItem item, PanelHit held, PanelDrop drop )
    {
        var places = drop.Target.Item - held.Item;
        if ( item.Page is not { } dragged )
        {
            return (places > 0 ? CommandNames.MoveBoardLater : CommandNames.MoveBoardEarlier, new BoardShift( _boards[held.Item].Id, Math.Abs( places ) ));
        }

        var page = dragged.Id;
        var anchor = drop.Target.Pages ? _pages[drop.Target.Item].Id : ( SceneId? ) null;
        if ( drop.Board is null && drop.Edge != 0 )
        {
            var destination = drop.Target.Item + (drop.Edge > 0 ? 1 : 0) - (held.Item < drop.Target.Item ? 1 : 0);
            places = destination - held.Item;
        }

        return drop.Board is { } board
            ? (drop.Copy ? CommandNames.CopyPageToBoard : CommandNames.MovePageToBoard, new PageTransfer( page, board, anchor, drop.Edge > 0 ))
            : (places > 0 ? CommandNames.MoveSceneLater : CommandNames.MoveSceneEarlier, new PageShift( page, Math.Abs( places ) ));
    }

    /// <summary>Whether <paramref name="item"/> is the page or board being dragged, drawn dimmed.</summary>
    private bool Dragged( bool pages, int item ) =>
        _drag is PanelDrag.Dragging dragging && Where( dragging.Item ) is { } held && held.Pages == pages && held.Item == item;

    /// <summary>Whether <paramref name="item"/> is what the dragged page or board would be let go on, drawn lit.</summary>
    private bool Target( bool pages, int item ) => DragDrop is { } drop && drop.Target.Pages == pages && drop.Target.Item == item;

    /// <summary>What letting go would do while a page or board is dragged, or why it could not, for the footer; none while nothing is.</summary>
    private string? DragText( )
    {
        if ( _drag is not PanelDrag.Dragging dragging || Where( dragging.Item ) is not { } held )
        {
            return null;
        }

        var name = dragging.Item.Page is { } page ? page.Name : _boards[held.Item].Name;
        if ( dragging.Drop is not { } drop )
        {
            return held.Pages ? _app.UiText.Boards.DropOnABoardToMoveIt( name ) : _app.UiText.Boards.DropAmongTheBoardsBesideItEsc( name );
        }

        var (command, value) = Dropped( dragging.Item, held, drop );
        if ( _app.Availability( command, value ) is { Available: false, Text: { } refused } )
        {
            return refused;
        }

        return drop.Board is { } board
            ? _app.UiText.Boards.DropPage( name, _app.Document.FindBoard( board )?.Name, drop.Copy )
            : _app.UiText.Boards.MoveHere( name );
    }
}
