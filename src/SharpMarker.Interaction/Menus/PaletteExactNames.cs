using System.Collections.Immutable;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Menus;

/// <summary>
/// The boards and pages with exactly the name typed. Their groups come first with them at the top, so that Enter goes there, and the one
/// shown comes after any other of that name. A command of that name keeps its place, so a command you know never changes what it does.
/// </summary>
internal static class PaletteExactNames
{
    /// <param name="query">What was typed.</param>
    /// <param name="commands">The labels of the commands the search found.</param>
    /// <param name="results">The palette's other rows.</param>
    internal static PaletteResult[] Find( string query, IEnumerable<string> commands, ImmutableArray<PaletteResult> results )
    {
        var typed = query.Trim( );
        if ( commands.Any( label => label.Equals( typed, StringComparison.OrdinalIgnoreCase ) ) )
        {
            return [];
        }

        return [.. results.Where( row => IsNamed( row, typed ) )];
    }

    private static bool IsNamed( PaletteResult row, string name ) =>
        row.Kind is PaletteKind.Boards or PaletteKind.Pages && row.Label.Equals( name, StringComparison.OrdinalIgnoreCase );
}
