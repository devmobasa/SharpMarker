using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;

namespace SharpMarker.Interaction.Find;

internal sealed partial class FindContext
{
    private int IndexOfMatch( TextMatch current )
    {
        for ( var index = 0; index < Matches.Length; index++ )
        {
            var match = Matches[index];
            if ( match.Page == current.Page && match.Shape == current.Shape )
            {
                return index;
            }
        }

        return -1;
    }

    private int StartingMatch( )
    {
        var pages = owner.State.Session.Document.PagesByBoard( ).ToArray( );
        var pageIndex = Array.FindIndex( pages, page => page.Id == Page );
        for ( var index = 0; index < Matches.Length; index++ )
        {
            var match = Matches[index];
            var matchPage = Array.FindIndex( pages, page => page.Id == match.Page );
            if ( matchPage > pageIndex || match.Page == Page && IsAtOrAfterView( match.Bounds ) )
            {
                return index;
            }
        }

        return 0;
    }

    private bool IsAtOrAfterView( Rect2 bounds )
    {
        var shown = Viewport.ToScreen( bounds );
        var free = FreeArea;

        return shown.Bottom >= free.Top && (shown.Top > free.Top || shown.Right >= free.Left);
    }
}
