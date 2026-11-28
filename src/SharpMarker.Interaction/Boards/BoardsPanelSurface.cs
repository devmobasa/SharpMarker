using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Text;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Boards;

/// <summary>
/// The boards and pages panel (F3, Ctrl+Shift+B): the boards, pinned first, beside pictures of the pages of the board being browsed.
/// Arrows or a click on a board browse it, and Enter or a double click opens it; Enter or a click on a page shows it. The panel stays open
/// and follows the page shown. + Board offers the new boards, and + Page adds a page to the board browsed and shows it. Typing filters the
/// boards and pages by name; Escape clears the filter, then closes. Tab moves between the boards and the pages. Each board and page has a
/// menu, from its ⋯ button, a right click or the menu key, and F2, Delete and Alt with an arrow rename, delete and move the focused one.
/// </summary>
internal sealed partial class BoardsPanelSurface : ISurface
{
    internal static readonly SurfaceId SurfaceId = new( LocalNames.Boards );

    private const string Toggle = "toggle_scene_list";

    private static readonly TimeSpan DoubleClick = TimeSpan.FromMilliseconds( 500 );

    private readonly IBoardsPanelContext _app;

    /// <summary>Each list keeps its own part of a wheel step, so half a step over one never moves the other.</summary>
    private readonly ScrollAccumulator _boardWheel = new( );

    private readonly ScrollAccumulator _pageWheel = new( );

    private string _filter = "";

    /// <summary>The pages have the focus, as when the panel opens on the page shown; otherwise the boards have it.</summary>
    private bool _onPages = true;

    /// <summary>The board browsed, whose pages show.</summary>
    private BoardId _board;

    /// <summary>The focused page, kept by its id as pages come and go.</summary>
    private SceneId? _page;

    /// <summary>+ Board, after the boards, or + Page, after the pages, has the focus in its list.</summary>
    private bool _onNewBoard;

    private bool _onNewPage;

    /// <summary>Where the focus was in each list when the panel last looked, so a deleted item hands it to the one now in its place.</summary>
    private int _lastBoard;

    private int _lastPage;

    private int _boardOffset;

    private int _cardOffset;

    /// <summary>Whether a key moved the focus last; only then does it show a focus ring.</summary>
    private bool _keyboard = true;

    private PanelHit? _hover;

    private PanelHit? _pressed;

    /// <summary>The board last clicked, and when, to tell a double click that opens it. Two clicks on one board pair wherever they land on it.</summary>
    private readonly ClickSequence _clicks = new( DoubleClick, float.PositiveInfinity );

    private BoardId _clickedBoard;

    /// <summary>The page shown when the panel last looked, and its board, so it follows a page shown or moved since.</summary>
    private SceneId _shown;

    private BoardId _shownBoard;

    private Document? _listed;

    private string? _listedFilter;

    private ImmutableArray<Board> _boards = [];

    private ImmutableArray<Scene> _pages = [];

    private BoardsPanelLayout? _layout;

    private (Rect2 Free, Size2 Size, int Items) _layoutKey;

    /// <param name="board">The board to browse, as one chosen in the board peek, else the board shown.</param>
    /// <param name="page">The page to focus on that board, else its active page or, on the board shown, the page shown.</param>
    internal BoardsPanelSurface( IBoardsPanelContext app, BoardId? board = null, SceneId? page = null, Point2? origin = null )
    {
        _app = app;
        _panelAnchor = origin ?? app.FreeArea.Center;
        _panelOpening = app.MotionReduced ? null : new( app.Clock, app.Clock.Timestamp, FrameSchedule.FrameMs );
        _shown = app.Scene.Id;
        _shownBoard = app.Scene.Board;
        _board = board ?? app.Scene.Board;
        _page = page ?? (_board == app.Scene.Board ? app.Scene.Id : ActivePage( _board ));
        Refresh( );
        Reveal( );
    }

    public SurfaceId Id => SurfaceId;

    public SurfaceTraits Traits => SurfaceTraits.Modal |
                                   SurfaceTraits.AcceptsKeys |
                                   SurfaceTraits.AcceptsText |
                                   SurfaceTraits.DismissOnOutsidePress |
                                   SurfaceTraits.Context;

    public int StackOrder => 30;

    public bool WantsKeys => true;

    public float CoordinateScale => Math.Max( ChromeMotion.MinimumScale, PanelAmount( ) );

    public Vector2 Shift => new( _panelAnchor.X * (1 - CoordinateScale), _panelAnchor.Y * (1 - CoordinateScale) );

    public long KeyboardFocusVersion { get; private set; }

    /// <summary>The input method's window opens by the filter, in the header.</summary>
    public TextInputSnapshot? TextInput => new( _filter,
        new( Layout.Bounds.Left, Layout.Bounds.Top, Layout.Bounds.Right, Layout.Bounds.Top + BoardsPanelLayout.Header ) );

    private BoardsPanelLayout Layout => _layout!;

    private bool Filtering => _filter.Trim( )
                                  .Length >
                              0;

    /// <summary>The board rows: the boards, then + Board unless filtering.</summary>
    private int BoardItems => _boards.Length + (Filtering ? 0 : 1);

    /// <summary>The cards: the pages, then + Page unless filtering or no board is listed.</summary>
    private int PageItems => _pages.Length + (Filtering || !Listed( _board ) ? 0 : 1);

    private int BoardFocus => _onNewBoard && !Filtering ? _boards.Length : BoardIndex( _board );

    private int PageFocus
    {
        get
        {
            if ( _onNewPage && PageItems > _pages.Length || _pages.IsEmpty )
            {
                return PageItems - 1;
            }

            var focused = PageIndex( _page );

            return focused >= 0 ? focused : Math.Max( 0, PageIndex( ActivePage( _board ) ) );
        }
    }

    /// <summary>The focused board, unless the focus is on the pages or on + Board.</summary>
    private Board? FocusedBoard => !_onPages && BoardFocus is var item && item >= 0 && item < _boards.Length ? _boards[item] : null;

    /// <summary>The focused page, unless the focus is on the boards or on + Page.</summary>
    private Scene? FocusedPage => _onPages && PageFocus is var item && item >= 0 && item < _pages.Length ? _pages[item] : null;

    public bool Contains( Point2 point ) => Layout.Bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) =>
        Contains( point ) ? button == MouseButton.Left ? Claim.Capture : Claim.Consume : Claim.None;

    public void Reflow( ) => Refresh( );

    public Outcome Handle( InputEvent input )
    {
        Refresh( );
        switch ( input )
        {
            case Tick tick:
                return SpringLoad( tick.Timestamp );
            case TextCommit when IsDragging:
                return Outcome.Consumed;
            case TextCommit commit:
                return Filter( TextEdit.RemoveTail( _filter, commit.DeleteBefore ) + commit.Text );
            case KeyEvent or KeyHoldCanceled { Key: AltKeys.Left or AltKeys.Right } when _drag is PanelDrag.Dragging dragging:
                return DragKey( input, dragging );
            case KeyEvent { Pressed: true } key:
                return Key( key );
            case PointerMoved motion:
                _hover = Hit( motion.Position );
                _keyboard = false;
                Drag( motion );

                return Outcome.Consumed;
            case PointerButton { Button: MouseButton.Left } button:
                return Button( button );
            case PointerButton { Button: MouseButton.Right, Pressed: true } button:
                return IsDragging ? Outcome.Consumed : SecondaryPress( button.Position );
            case Scrolled scroll:
                return Wheel( scroll );
            case InteractionCanceled { Reason: InteractionCanceled.OutsidePress }:
                Change( PanelDragEvent.Cancel );

                return Close( );
            case InteractionCanceled:
                // A cancel, such as the page changing under a press on a card, ends the press but leaves the panel open.
                _pressed = null;
                Change( PanelDragEvent.Cancel );

                return Outcome.Consumed;
            default:
                return Outcome.Ignored;
        }
    }

    /// <summary>
    /// Lists the boards and pages again when the session or the filter changed, browses the board of a page shown since the panel last looked,
    /// and lays the panel out for the free area.
    /// </summary>
    private void Refresh( )
    {
        var follow = Follow( );
        var boardsBefore = _boards;
        var pagesBefore = _pages;
        Relist( follow );
        if ( !_onNewPage && PageFocus is var focused and >= 0 && focused < _pages.Length )
        {
            // The page the focus falls back to, as when a filter hides the one it was on, becomes the focused one, so what is renamed, deleted
            // or moved is the page the focus shows.
            _page = _pages[focused].Id;
        }

        var key = (_app.FreeArea, _app.Size, BoardItems);
        var relaid = _layout is null || key != _layoutKey;
        if ( relaid )
        {
            _layoutKey = key;
            _layout = BoardsPanelLayout.For( key.FreeArea, key.Size, key.BoardItems );
        }

        _boardOffset = Math.Clamp( _boardOffset, 0, Layout.LastBoardOffset( BoardItems ) );
        _cardOffset = Math.Clamp( _cardOffset, 0, Layout.LastCardOffset( PageItems ) );

        // A change of the page shown, of the panel's shape or of what a list holds brings the focus back into view; a change within a page,
        // such as its drawing, leaves each list where the wheel put it.
        Reveal( follow || relaid || !Same( boardsBefore, _boards, board => board.Id ), follow || relaid || !Same( pagesBefore, _pages, page => page.Id ) );
        _lastBoard = Math.Max( 0, BoardFocus );
        _lastPage = Math.Max( 0, PageFocus );
    }

    /// <summary>Browses the board of a page shown or moved since the panel last looked, with that page focused.</summary>
    private bool Follow( )
    {
        if ( _app.Scene.Id == _shown && _app.Scene.Board == _shownBoard )
        {
            return false;
        }

        _shown = _app.Scene.Id;
        _shownBoard = _app.Scene.Board;
        _listed = null;
        if ( !_onPages && _app.Document.FindBoard( _board ) is null )
        {
            // The board browsed has gone, as when the shown board is deleted from the list: the focus goes to the board now in its place, as for
            // any other deleted board, rather than to the board shown in its stead.
            return true;
        }

        _board = _app.Scene.Board;
        _page = _shown;
        _onNewBoard = false;
        _onNewPage = false;

        return true;
    }

    /// <summary>
    /// Lists the boards and the browsed board's pages again when the session or the filter changed. A board a new filter leaves out gives way to
    /// the board shown, if listed, else the first; a board or page gone otherwise, as when deleted, gives way to the one now in its place, else
    /// the last.
    /// </summary>
    private void Relist( bool follow )
    {
        var document = _app.Document;
        if ( ReferenceEquals( document, _listed ) && _filter == _listedFilter )
        {
            return;
        }

        // A change to the session under a drag, such as a page closed elsewhere, ends it: what it would go on may be gone.
        if ( IsDragging )
        {
            _pressed = null;
            Change( PanelDragEvent.SessionChange );
        }

        var filtered = _filter != _listedFilter;
        if ( !filtered && Filtering && Hidden( document ) )
        {
            // The focused board or page, renamed so the filter no longer finds it, keeps the focus: the filter goes, so it shows.
            _filter = "";
        }

        var board = _board;
        _listed = document;
        _listedFilter = _filter;
        _boards = BoardsPanelListing.Boards( document, _filter );
        if ( !Listed( _board ) && !_boards.IsEmpty )
        {
            _board = filtered ? Listed( _app.Scene.Board ) ? _app.Scene.Board : _boards[0].Id : _boards[Math.Min( _lastBoard, _boards.Length - 1 )].Id;
        }

        _pages = BoardsPanelListing.Pages( document, _board, _filter );
        if ( !filtered && !follow && _board == board && !_onNewPage && PageIndex( _page ) < 0 && !_pages.IsEmpty )
        {
            _page = _pages[Math.Min( _lastPage, _pages.Length - 1 )].Id;
        }
    }

    /// <summary>Whether the focused board, or the focused page on the board browsed, is still there but the filter no longer finds it.</summary>
    private bool Hidden( Document document )
    {
        if ( !_onPages )
        {
            return document.FindBoard( _board ) is not null &&
                   BoardsPanelListing
                       .Boards( document, _filter )
                       .All( board => board.Id != _board );
        }

        return _page is { } page &&
               document
                   .PagesOf( _board )
                   .Any( item => item.Id == page ) &&
               BoardsPanelListing
                   .Pages( document, _board, _filter )
                   .All( item => item.Id != page );
    }

    /// <summary>Whether a list holds the same items as before, in the same order, whatever has changed within them.</summary>
    private static bool Same<T, TId>( ImmutableArray<T> before, ImmutableArray<T> after, Func<T, TId> id ) =>
        before == after ||
        before.Length == after.Length &&
        before
            .Select( id )
            .SequenceEqual( after.Select( id ) );

    private bool Listed( BoardId board ) => BoardIndex( board ) >= 0;

    private int BoardIndex( BoardId board )
    {
        for ( var index = 0; index < _boards.Length; index++ )
        {
            if ( _boards[index].Id == board )
            {
                return index;
            }
        }

        return -1;
    }

    private int PageIndex( SceneId? page )
    {
        for ( var index = 0; index < _pages.Length; index++ )
        {
            if ( _pages[index].Id == page )
            {
                return index;
            }
        }

        return -1;
    }

    private SceneId? ActivePage( BoardId board ) => _app.Document.FindBoard( board )?.ActivePage;

    /// <summary>Browses a board: its pages show, with its active page focused.</summary>
    private void Browse( BoardId board )
    {
        if ( board == _board && ReferenceEquals( _listed, _app.Document ) )
        {
            return;
        }

        _board = board;
        _page = ActivePage( board );
        _onNewPage = false;
        _pages = BoardsPanelListing.Pages( _app.Document, board, _filter );
        _cardOffset = 0;
    }

    private Outcome Filter( string filter )
    {
        _filter = TextEdit.Truncate( filter, 64 );

        // A filter hides + Board and + Page, so the focus goes to the board or page it finds.
        _onNewBoard = false;
        _onNewPage = false;
        Refresh( );
        Reveal( );

        return Outcome.Consumed;
    }

    private Outcome Close( )
    {
        var picture = _painted;
        _app.Close( );
        if ( !_app.MotionReduced && !picture.IsDefaultOrEmpty )
        {
            _app.ClosePicture( picture, _panelAnchor );
        }

        return Outcome.Consumed;
    }

    /// <summary>Focuses an item of the boards or of the pages; a board focused is browsed.</summary>
    private void Focus( bool pages, int item )
    {
        _onPages = pages;
        if ( pages )
        {
            _onNewPage = item >= _pages.Length;
            _page = _onNewPage ? _page : _pages[item].Id;

            return;
        }

        _onNewBoard = item >= _boards.Length;
        if ( !_onNewBoard )
        {
            Browse( _boards[item].Id );
        }
    }

    /// <summary>Scrolls the boards, the pages or both so their focused item shows.</summary>
    private void Reveal( bool boards = true, bool pages = true )
    {
        var board = BoardFocus;
        if ( boards && board >= 0 )
        {
            _boardOffset = Math.Clamp( _boardOffset, Math.Max( 0, board - Layout.BoardRows + 1 ), board );
        }

        if ( pages )
        {
            var row = Math.Max( 0, PageFocus ) / Layout.Columns;
            _cardOffset = Math.Clamp( Math.Clamp( _cardOffset, Math.Max( 0, row - Layout.CardRows + 1 ), row ), 0, Layout.LastCardOffset( PageItems ) );
        }
    }

    /// <summary>Opens the focused board or offers the new boards; shows the focused page or adds one to the board browsed.</summary>
    private Outcome Activate( )
    {
        if ( !_onPages )
        {
            var item = BoardFocus;

            return item < 0 ? Outcome.Consumed : item >= _boards.Length ? NewBoard( item ) : _app.Run( CommandNames.SwitchBoard, _boards[item].Id );
        }

        var page = PageFocus;

        return page < 0 ? Outcome.Consumed : page >= _pages.Length ? _app.Run( CommandNames.NewScene, _board ) :
            _app.Show( _pages[page].Id, Layout.CardAt( page, _cardOffset ) );
    }

    private Outcome NewBoard( int item )
    {
        var row = Layout.BoardRow( item, _boardOffset ) ?? Layout.Boards;

        return _app.OpenMenu( new( row.Left + 8, row.Bottom ), ProtocolNames.NewBoard, _app.UiText.Boards.NewBoard );
    }
}

/// <summary>A board row or card under the pointer, or the ⋯ button on it.</summary>
internal readonly record struct PanelHit( bool Pages, int Item, bool Menu = false );

file static class LocalNames
{
    internal const string Boards = "boards";
}
