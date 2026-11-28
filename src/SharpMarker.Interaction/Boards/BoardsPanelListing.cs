using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Boards;

/// <summary>
/// What the boards and pages panel lists for a filter. Every word of the filter, in any case, must appear in a page's board name and its
/// own name together, so "work budget" finds Budget on Work; a board is listed when its own name has every word or one of its pages is,
/// pinned boards first. With no filter every board and page is listed.
/// </summary>
internal static class BoardsPanelListing
{
    internal static ImmutableArray<Board> Boards( Document document, string filter )
    {
        var words = Words( filter );

        return
        [
            .. document
                .ListedBoards( )
                .Where( board => words.Length == 0 ||
                                 Matches( board.Name, words ) ||
                                 document
                                     .PagesOf( board.Id )
                                     .Any( page => Matches( board.Name + " " + page.Name, words ) ) )
        ];
    }

    internal static ImmutableArray<Scene> Pages( Document document, BoardId board, string filter )
    {
        var words = Words( filter );
        var name = document.FindBoard( board )
                       ?.Name ??
                   "";

        return
        [
            .. document
                .PagesOf( board )
                .Where( page => words.Length == 0 || Matches( name + " " + page.Name, words ) )
        ];
    }

    private static string[] Words( string filter ) => filter.Split( ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );

    private static bool Matches( string text, string[] words ) => words.All( word => text.Contains( word, StringComparison.OrdinalIgnoreCase ) );
}
