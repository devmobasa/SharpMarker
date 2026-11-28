using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Boards;

/// <summary>How the boards and pages panel draws itself: its plate, the filter, the board rows, the page cards and its keys.</summary>
internal sealed partial class BoardsPanelSurface
{
    private static readonly WidgetVisual PanelVisual = new( WidgetKinds.Panel, "" );

    private readonly DisplayListBuilder _paintBuilder = new( );

    private ImmutableArray<DisplayNode> _painted;

    private PaintKey? _paintKey;

    /// <summary>What the panel's picture depends on; the same key paints the same nodes.</summary>
    private readonly record struct PaintKey(
        Document? Document,
        SceneId Shown,
        string Filter,
        BoardId Board,
        bool OnPages,
        int BoardFocus,
        int PageFocus,
        int BoardOffset,
        int CardOffset,
        PanelHit? Hover,
        PanelHit? Pressed,
        bool Keyboard,
        string? Notice,
        BoardsPanelLayout Layout,
        bool Dragging,
        PanelDrop? Drop, string Language, bool BoardHints, Point2 DragPoint, long Motion );

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        Refresh( );
        var key = new PaintKey( _listed, _shown, _filter, _board, _onPages, BoardFocus,
            PageFocus, _boardOffset, _cardOffset, _hover, _pressed, _keyboard,
            _app.Notice, Layout, IsDragging, DragDrop, _app.UiText.Language, _app.BoardHints, DragPoint, _cardMotionAt );

        if ( _painted.IsDefault || key != _paintKey )
        {
            _paintBuilder.Clear( );
            Paint( _paintBuilder );
            _painted = _paintBuilder.Build( );
            _paintKey = key;
        }

        foreach ( var node in _painted )
        {
            builder.Add( node );
        }
    }

    private void Paint( DisplayListBuilder builder )
    {
        var bounds = Layout.Bounds;
        builder.Add( new( new( NodeLayer.Chrome, LocalNames.BoardsPanel, 0 ), bounds, NodeSpace.Screen, PanelVisual ) );
        builder.Add( new( new( NodeLayer.Chrome, LocalNames.BoardsHeader, 0 ),
            new( bounds.Left, bounds.Top, bounds.Right, bounds.Top + BoardsPanelLayout.Header ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.PanelHeader,
                 _app.UiText.Boards.BoardsAndPages )
            { Detail = Filtering ? _app.UiText.Boards.Filter( _filter ) : _app.UiText.Boards.TypeToFilter } ) );

        Boards( builder );
        Cards( builder );
        DragPicture( builder );
        builder.Add( new( new( NodeLayer.Chrome, LocalNames.BoardsFooter, 0 ),
            new( bounds.Left, bounds.Bottom - BoardsPanelLayout.Footer, bounds.Right, bounds.Bottom ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.Hint, DragText( ) ?? _app.Notice ?? Hint( ) ) ) );

        ScrollIndicator.Build( builder, LocalNames.BoardsBoards, Layout.Boards, _boardOffset, Layout.BoardRows, BoardItems,
            Layout.LastBoardOffset( BoardItems ), NodeLayer.Chrome );

        ScrollIndicator.Build( builder, LocalNames.BoardsPages, Layout.Pages, _cardOffset, Layout.CardRows, Layout.CardRowsOf( PageItems ),
            Layout.LastCardOffset( PageItems ), NodeLayer.Chrome );
    }

    private string Hint( ) =>
        _onPages
            ? _app.UiText.Boards.BoardsPanelKeysHint
            : _app.UiText.Boards.BoardsFooter;

    private Rect2 BoardContentBounds( Rect2 row, bool more )
    {
        var inset = more ? BoardSlotHints.MenuWidth : 0;
        if ( _app.BoardHints )
        {
            inset += BoardSlotHints.Width + 2 * BoardSlotHints.EdgeInset;
        }

        return new( row.Left, row.Top, row.Right - inset, row.Bottom );
    }

    private void Boards( DisplayListBuilder builder )
    {
        var document = _app.Document;
        for ( var item = _boardOffset; item < BoardItems; item++ )
        {
            if ( Layout.BoardRow( item, _boardOffset ) is not { } row )
            {
                break;
            }

            var focused = _keyboard && !_onPages && item == BoardFocus;
            var hovered = _hover is { Pages: false } hover && hover.Item == item || !_keyboard && !_onPages && item == BoardFocus;
            if ( item >= _boards.Length )
            {
                var availability = _app.Availability( CommandNames.NewBoard );
                builder.Add( new( new( NodeLayer.Chrome, LocalNames.BoardsBoard, item ), row, NodeSpace.Screen,
                    new WidgetVisual( WidgetKinds.Command, _app.UiText.Boards.NewBoard, availability.Available, focused )
                    {
                        Look = Widgets.WidgetLook.Action,
                        IconKey = ProtocolNames.MenuInsert,
                        Opens = true,
                        Hovered = hovered,
                        Detail = availability.Text
                    } ) );

                continue;
            }

            // The focused or hovered board shows its ⋯ button at the end of its row, where its count moves aside for it.
            var board = _boards[item];
            var count = document
                .PagesOf( board.Id )
                .Count( );

            var more = hovered || !_onPages && item == BoardFocus;
            builder.Add( new( new( NodeLayer.Chrome, LocalNames.BoardsBoard, item ), BoardContentBounds( row, more ),
                NodeSpace.Screen,
                new WidgetVisual( WidgetKinds.Command, board.Name, !Dragged( false, item ), focused, Target( false, item ) )
                {
                    Look = Widgets.WidgetLook.Action,
                    Hovered = hovered || board.Id == _board,
                    Detail = _app.UiText.Boards.PageCount( count, board.Pinned )
                } ) );

            builder.Add( new( new( NodeLayer.Chrome, LocalNames.BoardsLook, item ), new( row.Left + 8, row.Top, row.Left + 44, row.Bottom ), NodeSpace.Screen,
                new WidgetVisual( LocalNames.Look, board.Name )
                {
                    Look = Widgets.WidgetLook.Paper,
                    Color = board.Look.Color,
                    IconKey = ProtocolNames.Paper + board.Look.Paper.Kind,
                    Checked = board.Id == _app.Scene.Board
                } ) );

            AddBoardSlotHint( builder, document, board.Id, row, more );

            if ( more )
            {
                builder.Add( More( LocalNames.BoardsBoardMore, item, BoardsPanelLayout.BoardMenu( row ), new( false, item, true ) ) );
            }
        }

        if ( BoardItems == 0 )
        {
            builder.Add( new( new( NodeLayer.Chrome, LocalNames.BoardsEmpty, 0 ), Layout.Boards, NodeSpace.Screen,
                new WidgetVisual( WidgetKinds.Hint, _app.UiText.Boards.NoBoardsOrPagesMatch ) ) );
        }
    }

    private void AddBoardSlotHint( DisplayListBuilder builder, Document document, BoardId board, Rect2 row, bool more )
    {
        if ( !_app.BoardHints )
        {
            return;
        }

        var right = row.Right - (more ? BoardSlotHints.MenuInset : BoardSlotHints.EdgeInset);
        var chip = new Rect2( right - BoardSlotHints.Width, row.Top + BoardSlotHints.EdgeInset, right, row.Bottom - BoardSlotHints.EdgeInset );
        BoardSlotHints.Add( builder, document, board, chip, NodeLayer.Chrome, BoardSlotHints.Panel );
    }

    private void Cards( DisplayListBuilder builder )
    {
        var document = _app.Document;
        var first = _cardOffset * Layout.Columns;
        for ( var item = first; item < PageItems; item++ )
        {
            if ( Layout.CardAt( item, _cardOffset ) is not { } card )
            {
                break;
            }

            var focused = _keyboard && _onPages && item == PageFocus;
            var hovered = _hover is { Pages: true } hover && hover.Item == item || !_keyboard && _onPages && item == PageFocus;
            var pressed = _pressed is { Pages: true, Menu: false } press && press.Item == item;
            if ( item >= _pages.Length )
            {
                var availability = _app.Availability( CommandNames.NewScene, _board );
                builder.Add( new( new( NodeLayer.Chrome, LocalNames.BoardsCard, item ), card, NodeSpace.Screen,
                    new WidgetVisual( WidgetKinds.PageCard, availability.Text ?? _app.UiText.Boards.NewPage, availability.Available, focused, pressed )
                    {
                        Centered = true,
                        Hovered = hovered
                    } ) );

                continue;
            }

            var page = _pages[item];
            card = MovingCard( page.Id, item, card );
            builder.Add( new( new( NodeLayer.Chrome, LocalNames.BoardsCard, item ), card, NodeSpace.Screen, new WidgetVisual( WidgetKinds.PageCard,
                document.PagePlace( page )
                    .Index +
                1 +
                ". " +
                page.Name, !Dragged( true, item ), focused,
                pressed && !IsDragging || Target( true, item ) )
            { Checked = page.Id == _shown, Hovered = hovered } ) );

            if ( BoardsPanelLayout.Picture( card ) is { } picture )
            {
                builder.Add( new( new( NodeLayer.Chrome, LocalNames.BoardsPicture, item ), picture, NodeSpace.Screen,
                    new SceneThumbnailVisual( page, document.BackdropOf( page ), _app.Size ) ) );
            }

            if ( hovered || _onPages && item == PageFocus )
            {
                builder.Add( More( LocalNames.BoardsCardMore, item, BoardsPanelLayout.CardMenu( card ), new( true, item, true ) ) );
            }
        }

        if ( PageItems == 0 && Filtering )
        {
            builder.Add( new( new( NodeLayer.Chrome, LocalNames.BoardsEmpty, 1 ), Layout.Pages, NodeSpace.Screen,
                new WidgetVisual( WidgetKinds.Hint, _app.UiText.Boards.NoPagesMatch ) ) );
        }
    }

    /// <summary>A ⋯ button that opens a board's or page's menu, lit while the pointer is on it or presses it.</summary>
    private DisplayNode More( string owner, int item, Rect2 bounds, PanelHit hit ) => new( new( NodeLayer.Chrome, owner, item ), bounds, NodeSpace.Screen,
        new WidgetVisual( WidgetKinds.Button, _app.UiText.Boards.More, Pressed: _pressed == hit )
        {
            Look = Widgets.WidgetLook.Icon,
            IconKey = ProtocolNames.HistoryMore,
            Hovered = _hover == hit
        } );

    /// <summary>The footer shows a notice until it is due to go.</summary>
    public long? NextDeadline( long now )
    {
        var due = _app.Notice is null ? null : _app.NoticeDeadline;
        due = Deadlines.Earlier( due, SpringDue );
        due = Deadlines.Earlier( due, _app.MotionReduced ? null : _panelOpening?.Due );

        return Deadlines.Earlier( due, _app.MotionReduced ? null : _cardMotion?.Due );
    }
}

file static class LocalNames
{
    internal const string BoardsBoard = "boards:board";

    internal const string BoardsBoardMore = "boards:board-more";

    internal const string BoardsBoards = "boards:boards";

    internal const string BoardsCard = "boards:card";

    internal const string BoardsCardMore = "boards:card-more";

    internal const string BoardsEmpty = "boards:empty";

    internal const string BoardsFooter = "boards:footer";

    internal const string BoardsHeader = "boards:header";

    internal const string BoardsLook = "boards:look";

    internal const string BoardsPages = "boards:pages";

    internal const string BoardsPanel = "boards:panel";

    internal const string BoardsPicture = "boards:picture";

    internal const string Look = "Look";
}
