using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Boards;

/// <summary>
/// Where the board peek puts things. The strip hangs from the top of the output, centred and no wider than the output less its margins: a row
/// of page cards, each board's under its name and set apart from the next board's, and a footer that says what letting go does. Cards are
/// pictures of their pages with the name under them, shrunk on a short output and names alone when even a small picture does not fit; the
/// row shows whole cards only, from the first it is scrolled to.
/// </summary>
internal sealed class BoardPeekLayout
{
    internal const float Margin = 8;

    internal const float Padding = 12;

    /// <summary>The row of board names over their cards.</summary>
    internal const float Title = 26;

    internal const float Footer = 26;

    internal const float CardGap = 8;

    /// <summary>The space between the last card of one board and the first of the next.</summary>
    internal const float BoardGap = 20;

    /// <summary>The link at the end of the footer that continues into the boards and pages panel.</summary>
    internal const float LinkWidth = 168;

    private const float SmallestWidth = 420;

    private const float SmallestShownPicture = 16;

    private BoardPeekLayout( Rect2 bounds, Size2 card )
    {
        Bounds = bounds;
        Card = card;
    }

    /// <summary>The strip at rest, once it has slid in.</summary>
    internal Rect2 Bounds { get; }

    internal Size2 Card { get; }

    /// <summary>Where the cards may go, between the strip's padding.</summary>
    internal float Left => Bounds.Left + Padding;

    internal float Right => Bounds.Right - Padding;

    internal float CardTop => Bounds.Top + Title;

    internal Rect2 FooterBounds => new( Bounds.Left, Bounds.Bottom - Footer, Bounds.Right, Bounds.Bottom );

    /// <summary>The link to the boards and pages panel, at the right of the footer.</summary>
    internal Rect2 Link => new( MathF.Max( Bounds.Left, Bounds.Right - Padding - LinkWidth ), Bounds.Bottom - Footer, Bounds.Right - Padding,
        Bounds.Bottom - 2 );

    /// <summary>The narrowest card, a name alone, that the strip still shows; an output with no room for one opens the panel instead.</summary>
    private const float SmallestCard = 64;

    /// <summary>
    /// Whether an output has room for the strip at its smallest, one card of a name alone with the board's name over it and the footer under
    /// it; on a smaller output Peek at boards opens the boards and pages panel, which keeps a smallest layout of its own.
    /// </summary>
    internal static bool Fits( Size2 output ) => output.Width - 2 * Margin - 2 * Padding >= SmallestCard &&
                                                 output.Height - 2 * Margin >= Title + BoardsPanelLayout.LabelHeight + 8 + Footer;

    /// <summary>
    /// The layout of a strip on an output of <paramref name="output"/> for cards of the boards in <paramref name="boards"/>, one entry a card,
    /// as wide as they need up to the output's width less the margins. Its cards are the boards and pages panel's, so where the panel's cards are
    /// full size, as on any but a small output, their pictures are the same size and drawn once for both; on a small output they shrink to fit.
    /// </summary>
    internal static BoardPeekLayout For( Size2 output, ImmutableArray<BoardId> boards )
    {
        var aspect = Math.Clamp( output.Width / MathF.Max( 1, output.Height ), 1, 2.4f );
        var cardWidth = MathF.Max( SmallestCard, MathF.Min( BoardsPanelLayout.CardWidth, output.Width - 2 * Margin - 2 * Padding ) );
        var picture = cardWidth / aspect;
        var room = output.Height - 2 * Margin - Title - Footer - 8 - BoardsPanelLayout.LabelHeight;
        if ( picture > room )
        {
            // Short of room: a smaller picture, or, below the smallest worth showing, none and the name alone.
            picture = room < SmallestShownPicture ? 0 : room;
            cardWidth = picture > 0 ? picture * aspect : cardWidth;
        }

        var card = new Size2( cardWidth, picture + BoardsPanelLayout.LabelHeight );
        var widest = MathF.Max( 0, output.Width - 2 * Margin );
        var content = Span( boards, cardWidth ) + 2 * Padding;
        var width = MathF.Min( widest, MathF.Max( content, SmallestWidth ) );
        var height = Title + card.Height + 8 + Footer;
        var left = MathF.Round( (output.Width - width) / 2 );

        return new( new( left, Margin, left + width, Margin + height ), card );
    }

    /// <summary>The width every card takes laid out in one row, with the gaps between them.</summary>
    private static float Span( ImmutableArray<BoardId> boards, float cardWidth )
    {
        var width = 0f;
        for ( var item = 0; item < boards.Length; item++ )
        {
            width += cardWidth + (item == 0 ? 0 : boards[item] == boards[item - 1] ? CardGap : BoardGap);
        }

        return width;
    }

    /// <summary>
    /// The cards that show with the row scrolled to <paramref name="first"/>, from it on while each fits whole; the first always shows, so a
    /// strip narrower than a card still shows one.
    /// </summary>
    internal ImmutableArray<Rect2> Cards( ImmutableArray<BoardId> boards, int first )
    {
        var cards = ImmutableArray.CreateBuilder<Rect2>( );
        var x = Left;
        for ( var item = Math.Max( 0, first ); item < boards.Length; item++ )
        {
            if ( item > first )
            {
                x += boards[item] == boards[item - 1] ? CardGap : BoardGap;
            }

            if ( item > first && x + Card.Width > Right )
            {
                break;
            }

            cards.Add( new( x, CardTop, x + Card.Width, CardTop + Card.Height ) );
            x += Card.Width;
        }

        return cards.ToImmutable( );
    }

    /// <summary>
    /// The card to scroll to so that <paramref name="item"/> shows, moving the row as little as it can from <paramref name="first"/>, then
    /// back while that shows more cards and keeps every one shown, so the row does not end early when it could show more.
    /// </summary>
    internal int Reveal( ImmutableArray<BoardId> boards, int first, int item )
    {
        if ( boards.IsEmpty )
        {
            return 0;
        }

        item = Math.Clamp( item, 0, boards.Length - 1 );
        first = Math.Clamp( first, 0, item );
        while ( first < item && Last( boards, first ) < item )
        {
            first++;
        }

        while ( first > 0 && Last( boards, first - 1 ) >= Last( boards, first ) )
        {
            first--;
        }

        return first;
    }

    /// <summary>The last card that shows with the row scrolled to <paramref name="first"/>.</summary>
    internal int Last( ImmutableArray<BoardId> boards, int first )
    {
        var x = Left + Card.Width;
        var last = first;
        while ( last + 1 < boards.Length )
        {
            var next = x + (boards[last + 1] == boards[last] ? CardGap : BoardGap) + Card.Width;
            if ( next > Right )
            {
                break;
            }

            x = next;
            last++;
        }

        return last;
    }
}
