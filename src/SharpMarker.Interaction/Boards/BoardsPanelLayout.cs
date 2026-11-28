using SharpMarker.Domain;

namespace SharpMarker.Interaction.Boards;

/// <summary>
/// Where the boards and pages panel puts things. It is centred in the free area, with a header for its filter and a footer. The boards are a
/// column of rows beside the pages, or above them on an output narrower than <see cref="NarrowOutput"/>, where they show at most four rows and
/// fewer on a short output, so a row of pages always fits. The pages are cards in a grid as wide as their area, each a picture of the page
/// with its name under it, shrunk to fit when the area is small, and the name alone when even a small picture does not fit. On an output
/// too short for it, the panel is as tall as one board row and a row of names need, over the chrome. Both lists scroll by whole rows.
/// </summary>
internal sealed class BoardsPanelLayout
{
    internal const float Header = 40;

    internal const float Footer = 28;

    internal const float RowHeight = 36;

    internal const float LabelHeight = 22;

    internal const float Gap = 12;

    internal const float NarrowOutput = 720;

    private const float Padding = 12;

    private const float BoardColumn = 272;

    internal const float CardWidth = 160;

    private const float SmallestPicture = 60;

    /// <summary>The shortest the panel gets, one board row and a row of names, so it stays usable on a short output, over its chrome.</summary>
    private const float SmallestHeight = Header + Footer + RowHeight + Gap + LabelHeight + 8;

    /// <summary>A picture shorter than this is left out, and its card shows the page's name alone.</summary>
    private const float SmallestShownPicture = 16;

    private BoardsPanelLayout( Rect2 bounds, Rect2 boards, Rect2 pages, Size2 card, int columns )
    {
        Bounds = bounds;
        Boards = boards;
        Pages = pages;
        Card = card;
        Columns = columns;
    }

    internal Rect2 Bounds { get; }

    /// <summary>The area the board rows fill.</summary>
    internal Rect2 Boards { get; }

    /// <summary>The area the page cards fill.</summary>
    internal Rect2 Pages { get; }

    /// <summary>A page card: the picture and the name under it.</summary>
    internal Size2 Card { get; }

    internal int Columns { get; }

    internal bool Stacked => Pages.Top > Boards.Top;

    /// <summary>How many board rows show at once.</summary>
    internal int BoardRows => Math.Max( 1, ( int ) MathF.Floor( Boards.Height / RowHeight ) );

    /// <summary>How many rows of cards show at once.</summary>
    internal int CardRows => Math.Max( 1, ( int ) MathF.Floor( (Pages.Height + Gap) / (Card.Height + Gap) ) );

    /// <summary>The layout for <paramref name="boardItems"/> board rows in <paramref name="free"/>, on an output of <paramref name="output"/>.</summary>
    internal static BoardsPanelLayout For( Rect2 free, Size2 output, int boardItems )
    {
        var width = MathF.Max( 0, MathF.Min( free.Width - 32, 960 ) );
        var height = MathF.Min( MathF.Max( MathF.Min( free.Height - 32, 600 ), SmallestHeight ), MathF.Max( 0, output.Height - 16 ) );
        var top = Math.Clamp( free.Center.Y - height / 2, 8, MathF.Max( 8, output.Height - 8 - height ) );
        var bounds = new Rect2( free.Center.X - width / 2, top, free.Center.X + width / 2, top + height );
        var content = new Rect2( bounds.Left + Padding, bounds.Top + Header, MathF.Max( bounds.Left + Padding, bounds.Right - Padding ),
            MathF.Max( bounds.Top + Header, bounds.Bottom - Footer ) );

        var aspect = Math.Clamp( output.Width / MathF.Max( 1, output.Height ), 1, 2.4f );
        Rect2 boards;
        Rect2 pages;
        if ( output.Width < NarrowOutput )
        {
            var rows = Math.Clamp( ( int ) MathF.Floor( (content.Height - Gap - SmallestPicture - LabelHeight) / RowHeight ), 1,
                Math.Clamp( boardItems, 1, 4 ) );

            boards = new( content.Left, content.Top, content.Right, MathF.Min( content.Bottom, content.Top + rows * RowHeight ) );
            pages = new( content.Left, MathF.Min( content.Bottom, boards.Bottom + Gap ), content.Right, content.Bottom );
        }
        else
        {
            var column = MathF.Min( BoardColumn, content.Width / 2 );
            boards = new( content.Left, content.Top, content.Left + column, content.Bottom );
            pages = new( MathF.Min( content.Right, boards.Right + Gap ), content.Top, content.Right, content.Bottom );
        }

        var cardWidth = MathF.Min( CardWidth, pages.Width );
        var picture = cardWidth / aspect;
        if ( picture + LabelHeight > pages.Height )
        {
            // Short of room: a smaller picture, or, below the smallest worth showing, none and the name alone.
            picture = MathF.Max( 0, pages.Height - LabelHeight );
            picture = picture < SmallestShownPicture ? 0 : picture;
            cardWidth = picture > 0 ? picture * aspect : cardWidth;
        }

        var columns = Math.Max( 1, ( int ) MathF.Floor( (pages.Width + Gap) / (cardWidth + Gap) ) );

        return new( bounds, boards, pages, new( cardWidth, picture + LabelHeight ), columns );
    }

    /// <summary>The furthest the board rows scroll, by whole rows.</summary>
    internal int LastBoardOffset( int items ) => Math.Max( 0, items - BoardRows );

    /// <summary>The furthest the card rows scroll, by whole rows.</summary>
    internal int LastCardOffset( int items ) => Math.Max( 0, CardRowsOf( items ) - CardRows );

    internal int CardRowsOf( int items ) => (items + Columns - 1) / Columns;

    /// <summary>Board row <paramref name="item"/> with the rows scrolled by <paramref name="offset"/>, or null when it does not show.</summary>
    internal Rect2? BoardRow( int item, int offset )
    {
        var row = item - offset;
        if ( row < 0 || row >= BoardRows )
        {
            return null;
        }

        var top = Boards.Top + row * RowHeight;

        return new( Boards.Left, top, Boards.Right, top + RowHeight );
    }

    /// <summary>Card <paramref name="item"/> with the card rows scrolled by <paramref name="offset"/>, or null when it does not show.</summary>
    internal Rect2? CardAt( int item, int offset )
    {
        var row = item / Columns - offset;
        if ( row < 0 || row >= CardRows )
        {
            return null;
        }

        var left = Pages.Left + item % Columns * (Card.Width + Gap);
        var top = Pages.Top + row * (Card.Height + Gap);

        return new( left, top, left + Card.Width, top + Card.Height );
    }

    /// <summary>The ⋯ button at the end of a board row, which opens the board's menu.</summary>
    internal static Rect2 BoardMenu( Rect2 row ) => new( row.Right - 32, row.Top + 4, row.Right - 4, row.Bottom - 4 );

    /// <summary>The ⋯ button in the top right corner of a card, which opens the page's menu; on a card of a name alone, beside it.</summary>
    internal static Rect2 CardMenu( Rect2 card )
    {
        var side = MathF.Max( 0, MathF.Min( 24, card.Height - 4 ) );

        return new( card.Right - side - 6, card.Top + 2, card.Right - 6, card.Top + 2 + side );
    }

    /// <summary>The picture part of a card, or none on a card too small for one.</summary>
    internal static Rect2? Picture( Rect2 card ) => card is { Width: > 16, Height: > LabelHeight + 12 }
        ? new( card.Left + 4, card.Top + 4, card.Right - 4, card.Bottom - LabelHeight )
        : null;

    /// <summary>The board row under <paramref name="point"/>, among <paramref name="items"/> scrolled by <paramref name="offset"/>.</summary>
    internal int? BoardHit( Point2 point, int items, int offset )
    {
        if ( !Boards.Contains( point ) )
        {
            return null;
        }

        var item = offset + ( int ) MathF.Floor( (point.Y - Boards.Top) / RowHeight );

        return item < items && BoardRow( item, offset ) is { } row && row.Contains( point ) ? item : null;
    }

    /// <summary>The card under <paramref name="point"/>, among <paramref name="items"/> scrolled by <paramref name="offset"/>.</summary>
    internal int? CardHit( Point2 point, int items, int offset )
    {
        if ( !Pages.Contains( point ) )
        {
            return null;
        }

        var column = ( int ) MathF.Floor( (point.X - Pages.Left) / (Card.Width + Gap) );
        var row = offset + ( int ) MathF.Floor( (point.Y - Pages.Top) / (Card.Height + Gap) );
        var item = row * Columns + column;

        return column < Columns && item < items && CardAt( item, offset ) is { } card && card.Contains( point ) ? item : null;
    }
}
