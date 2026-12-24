using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Boards;

/// <summary>
/// How the board peek draws itself: its plate, each board's name over its cards, the cards with the pictures the boards and pages panel draws,
/// and the footer with what letting go does and the link to the panel. Everything is drawn where the slide has it.
/// </summary>
internal sealed partial class BoardPeekSurface
{
    public void Reflow( )
    {
        _snapped |= Showing && _app.MotionReduced;
        if ( _snapped )
        {
            _slide?.WakeAt( null );
        }

        Refresh( );
    }

    private static readonly WidgetVisual StripVisual = new( WidgetKind.Panel, "" );

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        Refresh( );
        if ( !Showing )
        {
            return;
        }

        var document = _app.Document;
        var lift = Lift;
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.PeekStrip, 0 ), Drawn( Layout.Bounds ), NodeSpace.Screen, StripVisual ) );
        var cards = Layout.Cards( _boards, _first );
        var chosen = Chosen;
        var start = 0;
        for ( var index = 0; index < cards.Length; index++ )
        {
            var item = _first + index;
            var card = Lifted( cards[index], lift );
            Card( builder, document, item, card, item == chosen );
            if ( index == cards.Length - 1 || _boards[item + 1] != _boards[item] )
            {
                // The board's name over its cards that show.
                var name = document.FindBoard( _boards[item] )
                               ?.Name ??
                           "";

                var title = new Rect2( Lifted( cards[start], lift )
                    .Left, card.Top - BoardPeekLayout.Title, card.Right, card.Top );

                builder.Add( new( new( NodeLayer.Overlay, LocalNames.PeekBoard, _first + start ), BoardTitleBounds( title ), NodeSpace.Screen,
                    new WidgetVisual( WidgetKind.SectionHeader, name ) { Checked = _boards[item] == _app.Scene.Board } ) );

                if ( _app.BoardHints )
                {
                    var chip = new Rect2( title.Right - BoardSlotHints.Width, title.Top, title.Right, title.Bottom );
                    BoardSlotHints.Add( builder, document, _boards[item], chip, NodeLayer.Overlay, BoardSlotHints.Peek );
                }

                start = index + 1;
            }
        }

        More( builder, cards.Length, lift );
        var footer = Drawn( Layout.FooterBounds );
        var link = Drawn( Layout.Link );

        // On a narrow strip the link keeps its place and the hint gets what is left, if anything.
        var hint = MathF.Min( footer.Left + BoardPeekLayout.Padding, link.Left );
        builder.Add( new( new( NodeLayer.Overlay, LocalNames.PeekFooter, 0 ), new( hint, footer.Top, link.Left, footer.Bottom ), NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Hint, Hint( ) ) ) );

        builder.Add( new( new( NodeLayer.Overlay, LocalNames.PeekLink, 0 ), link, NodeSpace.Screen,
            new WidgetVisual( WidgetKind.Button, _app.UiText.Boards.AllBoardsAndPages, Pressed: _pressedLink )
            {
                Look = Widgets.WidgetLook.Link,
                Hovered = _hoverLink
            } ) );
    }

    private Rect2 BoardTitleBounds( Rect2 title ) => _app.BoardHints
        ? new( title.Left, title.Top, title.Right - BoardSlotHints.Width, title.Bottom )
        : title;

    private static Rect2 Lifted( Rect2 bounds, float lift ) => lift == 0 ? bounds : new( bounds.Left, bounds.Top - lift, bounds.Right, bounds.Bottom - lift );

    /// <summary>
    /// A page's card, with the picture the boards and pages panel draws, or a board's card when it has no pages yet. The card chosen is lit as
    /// a pressed one is, so it stands apart from the page shown, which is ringed.
    /// </summary>
    private void Card( DisplayListBuilder builder, Document document, int item, Rect2 card, bool chosen )
    {
        if ( _scenes[item] is not { } page )
        {
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.PeekCard, item ), card, NodeSpace.Screen,
                new WidgetVisual( WidgetKind.PageCard, _app.UiText.Boards.NoPagesYet, Focused: chosen, Pressed: chosen || _pressedItem == _items[item] )
                {
                    Centered = true,
                    Hovered = chosen
                } ) );

            return;
        }

        var label = document.PagePlace( page )
                        .Index +
                    1 +
                    ". " +
                    page.Name;

        builder.Add( new( new( NodeLayer.Overlay, LocalNames.PeekCard, item ), card, NodeSpace.Screen,
            new WidgetVisual( WidgetKind.PageCard, label, Focused: chosen, Pressed: chosen || _pressedItem == _items[item] )
            {
                Checked = page.Id == _app.Scene.Id,
                Hovered = chosen
            } ) );

        if ( BoardsPanelLayout.Picture( card ) is { } picture )
        {
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.PeekPicture, item ), picture, NodeSpace.Screen,
                new SceneThumbnailVisual( page, document.BackdropOf( page ), _app.Size ) ) );
        }
    }

    /// <summary>Arrows at either end of the row while cards are out of view on that side.</summary>
    private void More( DisplayListBuilder builder, int shown, float lift )
    {
        var middle = Layout.CardTop + Layout.Card.Height / 2 - lift;
        if ( _first > 0 )
        {
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.PeekMore, 0 ), new( Layout.Bounds.Left, middle - 10, Layout.Left, middle + 10 ),
                NodeSpace.Screen, new WidgetVisual( WidgetKind.Hint, "‹" ) { Centered = true } ) );
        }

        if ( _first + shown < _items.Length )
        {
            builder.Add( new( new( NodeLayer.Overlay, LocalNames.PeekMore, 1 ), new( Layout.Right, middle - 10, Layout.Bounds.Right, middle + 10 ),
                NodeSpace.Screen, new WidgetVisual( WidgetKind.Hint, "›" ) { Centered = true } ) );
        }
    }

    /// <summary>What letting go, or Enter, does now, and how to choose.</summary>
    private string Hint( )
    {
        var target = Chosen is { } chosen ? Target( chosen ) : null;
        if ( _key is null )
        {
            return target is null ? _app.UiText.Boards.ClickAPageOrAndEnterEscClose : _app.UiText.Boards.EnterOrAClickShowsEscClose( target );
        }

        var key = KeyName( );

        return target is null ? _app.UiText.Boards.PointOrToChooseThenLetGo( key ) : _app.UiText.Boards.LetGoOfToShowEscCancel( key, target );
    }

    /// <summary>How the footer names a card: its board and page, or the board it opens.</summary>
    private string Target( int item )
    {
        var board = _app.Document.FindBoard( _boards[item] )
                        ?.Name ??
                    "";

        return _scenes[item] is { } page ? board + " · " + page.Name : board;
    }

    /// <summary>The key held, as its binding to Peek at boards shows it.</summary>
    private string KeyName( )
    {
        var command = _app.Commands.Get( CommandNames.PeekBoards );
        foreach ( var binding in _app.Commands.Bindings( command.Id ) )
        {
            if ( binding.Chord.Key == _key )
            {
                return binding.Display;
            }
        }

        return _app.UiText.Boards.KeyFallback;
    }
}

file static class LocalNames
{
    internal const string PeekBoard = "peek:board";

    internal const string PeekCard = "peek:card";

    internal const string PeekFooter = "peek:footer";

    internal const string PeekLink = "peek:link";

    internal const string PeekMore = "peek:more";

    internal const string PeekPicture = "peek:picture";

    internal const string PeekStrip = "peek:strip";
}
