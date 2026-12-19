using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Boards;

/// <summary>The boards and pages panel's keys, pointer and wheel.</summary>
internal sealed partial class BoardsPanelSurface : ILocalizedCommandRefusal
{
    public string CommandRefusal( UiText text ) => text.Boards.CloseBoardsAndPagesFirst;

    public Outcome? HandleCommand( string name )
    {
        if ( name is not (Toggle or BoardPeekSurface.Command) )
        {
            return null;
        }

        _app.KeyUsed( name );

        return Close( );
    }

    private Outcome Key( KeyEvent key )
    {
        if ( _app
                .Commands.Matches( key )
                .FirstOrDefault( command => command.Name is Toggle or BoardPeekSurface.Command ) is { } own )
        {
            // The panel's own keys close it, and so does the peek's, which a tap opens it with: the key is known, as when it opens it.
            _app.KeyUsed( own.Name );

            return Close( );
        }

        _keyboard = true;
        if ( Manage( key ) is { } managed )
        {
            return managed;
        }

        switch ( key.Key )
        {
            case KeyCode.Escape:
                return Filtering ? Filter( "" ) : Close( );
            case KeyCode.Enter:
                return key.Repeat ? Outcome.Consumed : Activate( key.Mods.HasFlag( Modifiers.Shift ) );
            case KeyCode.Tab:
                Switch( !_onPages );

                return Outcome.Consumed;
            case KeyCode.Backspace:
                return Filter( key.Mods.HasFlag( Modifiers.Ctrl ) ? TextEdit.RemoveWord( _filter ) : TextEdit.RemoveTail( _filter, 1 ) );
            case KeyCode.U when key.Mods == Modifiers.Ctrl:
                return Filter( "" );
        }

        if ( Move( key ) )
        {
            Reveal( );

            return Outcome.Consumed;
        }

        return key.Mods is Modifiers.None or Modifiers.Shift && key.Text.Length > 0 ? Filter( _filter + key.Text ) : Outcome.Consumed;
    }

    /// <summary>
    /// The keys that manage the focused board or page: F2 renames it, Delete deletes a page and asks before deleting a board, the menu key opens
    /// its menu, and Alt with an arrow moves it. None of them repeats, and on + Board or + Page they do nothing.
    /// </summary>
    private Outcome? Manage( KeyEvent key )
    {
        var menu = key.Key == KeyCode.Menu ||
                   _app
                       .Commands.Matches( key )
                       .Any( command => command.Name == CommandNames.OpenSelectionProperties );

        var move = key is { Mods: Modifiers.Alt, Key: KeyCode.ArrowUp or KeyCode.ArrowDown or KeyCode.ArrowLeft or KeyCode.ArrowRight };
        if ( !menu && !move && !(key is { Mods: Modifiers.None, Key: KeyCode.F2 or KeyCode.Delete }) )
        {
            return null;
        }

        var board = FocusedBoard;
        var page = FocusedPage;
        if ( key.Repeat && !move || board is null && page is null )
        {
            return Outcome.Consumed;
        }

        if ( menu )
        {
            return ItemMenu( Anchor( ) );
        }

        if ( move )
        {
            return Reorder( key.Key is KeyCode.ArrowDown or KeyCode.ArrowRight );
        }

        if ( key.Key == KeyCode.F2 )
        {
            return page is not null ? _app.Run( CommandNames.RenameScene, page.Id ) : _app.Run( CommandNames.RenameBoard, board!.Id );
        }

        return page is not null ? _app.Run( CommandNames.DeleteScene, page.Id ) : AskToDelete( board! );
    }

    /// <summary>Moves the focused board up or down among the boards listed beside it, or the focused page earlier or later on its board.</summary>
    private Outcome Reorder( bool later )
    {
        if ( FocusedPage is { } page )
        {
            return _app.Run( later ? CommandNames.MoveSceneLater : CommandNames.MoveSceneEarlier, page.Id );
        }

        return _app.Run( later ? CommandNames.MoveBoardLater : CommandNames.MoveBoardEarlier, FocusedBoard!.Id );
    }

    /// <summary>A board is deleted once its Delete row, naming the pages that go with it, is chosen; the live desktop's board is not deleted.</summary>
    private Outcome AskToDelete( Board board ) => board.Id == BoardId.Overlay
        ? _app.Run( CommandNames.DeleteBoard, board.Id )
        : _app.OpenMenu( Anchor( ), ProtocolNames.DeleteBoard, board.Name, board.Id );

    /// <summary>Opens the focused board's or page's menu at <paramref name="anchor"/>.</summary>
    private Outcome ItemMenu( Point2 anchor ) => FocusedPage is { } page ? _app.OpenMenu( anchor, ProtocolNames.PageActions, page.Name, page.Id ) :
        FocusedBoard is { } board ? _app.OpenMenu( anchor, ProtocolNames.BoardActions, board.Name, board.Id ) : Outcome.Consumed;

    /// <summary>Where a menu for the focused item opens from the keyboard: under its row, or under the top of its card.</summary>
    private Point2 Anchor( )
    {
        if ( _onPages && Layout.CardAt( PageFocus, _cardOffset ) is { } card )
        {
            return new( card.Left + 8, card.Top + 24 );
        }

        return Layout.BoardRow( BoardFocus, _boardOffset ) is { } row ? new( row.Left + 8, row.Bottom ) : Layout.Bounds.Center;
    }

    /// <summary>Moves the focus to the boards or the pages, when the list moved to has anything in it.</summary>
    private void Switch( bool pages )
    {
        if ( (pages ? PageItems : BoardItems) > 0 && pages != _onPages )
        {
            // A key held to move within one list stops at the other.
            KeyboardFocusVersion++;
            _onPages = pages;
            Reveal( );
        }
    }

    /// <summary>
    /// Moves the focus by an arrow, Home, End, Page Up or Page Down in the list that has it: by one, or by a row of cards. Beside each other,
    /// Right from the boards and Left from the first column of cards cross over.
    /// </summary>
    private bool Move( KeyEvent key )
    {
        var pages = _onPages;
        var items = pages ? PageItems : BoardItems;
        var focus = pages ? PageFocus : BoardFocus;
        var across = pages ? 1 : 0;
        var down = pages ? Layout.Columns : 1;
        var page = pages ? Layout.Columns * Layout.CardRows : Layout.BoardRows;
        if ( !Layout.Stacked && (key.Key == KeyCode.ArrowRight && !pages || key.Key == KeyCode.ArrowLeft && pages && focus % Layout.Columns == 0) )
        {
            Switch( !pages );

            return true;
        }

        int? target = key.Key switch
        {
            KeyCode.ArrowLeft => focus - across,
            KeyCode.ArrowRight => focus + across,
            KeyCode.ArrowUp => focus - down,
            KeyCode.ArrowDown => focus + down,
            KeyCode.PageUp => focus - page,
            KeyCode.PageDown => focus + page,
            KeyCode.Home => 0,
            KeyCode.End => items - 1,
            _ => null
        };

        if ( target is not { } moved )
        {
            return false;
        }

        // Down from the last row of cards stays there; from the row above it, it goes to the last card.
        if ( items > 0 && !(key.Key == KeyCode.ArrowDown && pages && focus / down == (items - 1) / down) )
        {
            Focus( pages, Math.Clamp( moved, 0, items - 1 ) );
        }

        return true;
    }

    /// <summary>The board row or card under <paramref name="point"/>, and whether on its ⋯ button.</summary>
    private PanelHit? Hit( Point2 point )
    {
        if ( Layout.BoardHit( point, BoardItems, _boardOffset ) is { } board )
        {
            return new( false, board, board < _boards.Length &&
                                      Layout.BoardRow( board, _boardOffset ) is { } row &&
                                      BoardsPanelLayout
                                          .BoardMenu( row )
                                          .Contains( point ) );
        }

        return Layout.CardHit( point, PageItems, _cardOffset ) is { } card
            ? new( true, card, card < _pages.Length &&
                               Layout.CardAt( card, _cardOffset ) is { } bounds &&
                               BoardsPanelLayout
                                   .CardMenu( bounds )
                                   .Contains( point ) )
            : null;
    }

    private Outcome Button( PointerButton button )
    {
        // A press focuses the item under it, and a release on the same item acts on it.
        var hit = Hit( button.Position );
        if ( button.Pressed )
        {
            _pressed = hit;
            Hold( hit, button.Position );
            if ( hit is { } item )
            {
                KeyboardFocusVersion++;
                Focus( item.Pages, item.Item );
            }

            return Outcome.Consumed;
        }

        var pressed = _pressed;
        _pressed = null;
        if ( _drag is PanelDrag.Dragging dragging )
        {
            return Drop( dragging, button.Position, button.Mods.HasFlag( Modifiers.Alt ) );
        }

        // A press holds its page or board by its id: a release acts only on that same one, where it is now, not on one put in its place.
        var same = _drag.HeldItem is not { } holding || Where( holding ) == hit;
        Change( PanelDragEvent.Release );
        if ( hit is not { } released || released != pressed || !same )
        {
            return Outcome.Consumed;
        }

        if ( released.Menu )
        {
            return ItemMenu( button.Position );
        }

        var stay = button.Mods.HasFlag( Modifiers.Shift );
        if ( released.Pages || released.Item >= _boards.Length )
        {
            return Activate( stay );
        }

        // A second click on a board soon after the first opens it.
        var board = _boards[released.Item].Id;
        var twice = _clickedBoard == board && _clicks.Follows( button.Position, button.Timestamp, _app.Clock );
        if ( twice )
        {
            _clicks.Forget( );
        }
        else
        {
            _clicks.Record( button.Position, button.Timestamp );
            _clickedBoard = board;
        }

        return twice ? OpenBoard( board, stay ) : Outcome.Consumed;
    }

    /// <summary>
    /// Enter or a click on a page opens it and closes the panel; on + Page it adds a page. Enter on a board goes on to its pages, on its active
    /// page, or opens a board with none listed; on + Board it offers the new boards. With <paramref name="stay"/>, as with Shift, the panel stays.
    /// </summary>
    private Outcome Activate( bool stay )
    {
        if ( !_onPages )
        {
            return ActivateBoard( BoardFocus, stay );
        }

        var page = PageFocus;
        if ( page < 0 )
        {
            return Outcome.Consumed;
        }

        if ( page >= _pages.Length )
        {
            return _app.Run( CommandNames.NewScene, _board );
        }

        var chosen = _pages[page].Id;
        var shown = _app.Show( chosen, Layout.CardAt( page, _cardOffset ) );

        return CloseAfter( shown, stay || _app.Scene.Id != chosen );
    }

    private Outcome ActivateBoard( int item, bool stay )
    {
        if ( item < 0 )
        {
            return Outcome.Consumed;
        }

        if ( item >= _boards.Length )
        {
            return NewBoard( item );
        }

        if ( !stay && !_pages.IsEmpty )
        {
            Switch( pages: true );

            return Outcome.Consumed;
        }

        return OpenBoard( _boards[item].Id, stay );
    }

    /// <summary>Shows a board's active page and closes the panel, or with <paramref name="stay"/> leaves it open.</summary>
    private Outcome OpenBoard( BoardId board, bool stay )
    {
        var opened = _app.Run( CommandNames.SwitchBoard, board );

        return CloseAfter( opened, stay || _app.Scene.Board != board );
    }

    /// <summary>Closes the panel once a page or board is open, unless it should stay open or the choice was refused and nothing changed.</summary>
    private Outcome CloseAfter( Outcome chosen, bool keepOpen ) => keepOpen ? chosen : chosen.Combine( Close( ) );

    /// <summary>A secondary press on a board or page focuses it and opens its menu where it was pressed.</summary>
    private Outcome SecondaryPress( Point2 point )
    {
        if ( Hit( point ) is not { } hit )
        {
            return Outcome.Consumed;
        }

        _keyboard = false;
        KeyboardFocusVersion++;
        Focus( hit.Pages, hit.Item );

        return ItemMenu( point );
    }

    private Outcome Wheel( Scrolled scroll )
    {
        var pages = Layout.Pages.Contains( scroll.Position );
        if ( Layout.Boards.Contains( scroll.Position ) )
        {
            _boardOffset = Math.Clamp( _boardOffset - _boardWheel.Take( scroll ), 0, Layout.LastBoardOffset( BoardItems ) );
        }
        else if ( pages )
        {
            _cardOffset = Math.Clamp( _cardOffset - _pageWheel.Take( scroll ), 0, Layout.LastCardOffset( PageItems ) );
        }

        KeepInView( pages );
        if ( _drag is PanelDrag.Dragging dragging && Where( dragging.Item ) is { } held )
        {
            // The list moved under the pointer: what a drag would be let go on is what is under it now.
            _hover = Hit( scroll.Position );
            var aim = AimAt( dragging.Item, held, scroll.Position, scroll.Mods.HasFlag( Modifiers.Alt ) );
            Change( new PanelDragEvent.WheelMoved( scroll.Position, aim ) );
        }

        return Outcome.Consumed;
    }

    /// <summary>
    /// After the wheel scrolled the list with the focus, moves the focus to its nearest item still showing, so Enter never acts on a hidden one;
    /// a key held before then stops.
    /// </summary>
    private void KeepInView( bool pages )
    {
        if ( pages != _onPages )
        {
            return;
        }

        var focus = pages ? PageFocus : BoardFocus;
        var first = pages ? _cardOffset * Layout.Columns : _boardOffset;
        var last = Math.Min( pages ? PageItems : BoardItems, pages ? (_cardOffset + Layout.CardRows) * Layout.Columns : _boardOffset + Layout.BoardRows ) - 1;
        if ( focus < 0 || last < first || focus >= first && focus <= last )
        {
            return;
        }

        KeyboardFocusVersion++;
        Focus( pages, Math.Clamp( focus, first, last ) );
    }
}
