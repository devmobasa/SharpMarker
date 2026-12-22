using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Text;

/// <summary>The header of a panel that typing filters: its title and, at the end, the filter with its caret, or a hint until something is typed.</summary>
internal static class FilterHeader
{
    /// <param name="header">The header with its hint, as it shows until something is typed.</param>
    /// <param name="caption">Puts the filter into the language's words, such as "Filter: board".</param>
    internal static WidgetVisual WithFilter( this WidgetVisual header, SingleLineField filter, Func<string, string> caption )
    {
        if ( string.IsNullOrWhiteSpace( filter.Composed ) )
        {
            return header;
        }

        var typed = filter
            .Visual( header.Detail ?? "" )
            .Within( caption );

        return header with { Detail = typed.Composed, Decoration = new TypedDetail( typed ) };
    }
}
