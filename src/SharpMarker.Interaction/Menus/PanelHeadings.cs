using System.Collections.Immutable;

namespace SharpMarker.Interaction.Menus;

/// <summary>
/// The headings of a grouped list, such as the palette's. A heading never takes the focus. While the rows are scrolled into a group, its
/// heading is drawn in the first place instead of the row there, so the group stays named, and a heading is never drawn in the last place,
/// where none of its group would follow it.
/// </summary>
internal static class PanelHeadings
{
    private static bool IsHeading( ImmutableArray<CommandPanelRow> rows, int index ) => rows[index].IsHeading;

    /// <summary>The focus moved off a heading the way the key moved it, or the other way at the end of the rows.</summary>
    internal static int SkipHeading( ImmutableArray<CommandPanelRow> rows, int focus, bool backwards )
    {
        if ( focus < 0 || focus >= rows.Length || !IsHeading( rows, focus ) )
        {
            return focus;
        }

        var direction = backwards ? -1 : 1;

        return NextCommand( rows, focus, direction ) ?? NextCommand( rows, focus, -direction ) ?? focus;
    }

    /// <summary>
    /// The row drawn in a place of the rows shown from <paramref name="scroll"/> to <paramref name="last"/>: the heading of the group scrolled
    /// into over its first row shown, and none for a heading in the last place.
    /// </summary>
    internal static int? Shown( ImmutableArray<CommandPanelRow> rows, int index, int scroll, int last )
    {
        if ( index == scroll && GroupHeading( rows, scroll ) is { } heading )
        {
            return heading;
        }

        if ( index == last && index > scroll && index < rows.Length && IsHeading( rows, index ) )
        {
            return null;
        }

        return index;
    }

    private static int? GroupHeading( ImmutableArray<CommandPanelRow> rows, int scroll )
    {
        if ( scroll <= 0 || scroll >= rows.Length || IsHeading( rows, scroll ) )
        {
            return null;
        }

        for ( var index = scroll - 1; index >= 0; index-- )
        {
            if ( IsHeading( rows, index ) )
            {
                return index;
            }
        }

        return null;
    }

    private static int? NextCommand( ImmutableArray<CommandPanelRow> rows, int focus, int direction )
    {
        for ( var index = focus + direction; index >= 0 && index < rows.Length; index += direction )
        {
            if ( !IsHeading( rows, index ) )
            {
                return index;
            }
        }

        return null;
    }
}
