using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// One panel of the canvas menu: its rows, where it is, its current row and how far it is scrolled. A separator is 8 px and every other
/// row 32 px; a scrolling panel ends on a whole row. The header and footer are the space above and below the rows.
/// </summary>
internal sealed class MenuColumn( IReadOnlyList<MenuEntry> entries, float header, float footer, Func<MenuEntry, bool> available )
{
    internal const float RowHeight = 32;

    private readonly ScrollAccumulator _wheel = new( );

    internal IReadOnlyList<MenuEntry> Entries => entries;

    internal int Count => entries.Count;

    internal float Header => header;

    internal float Footer => footer;

    internal Rect2 Bounds { get; private set; }

    internal int Focus { get; set; }

    internal int Scroll { get; private set; }

    internal int? Hover { get; set; }

    /// <summary>What the panel paints from, so that a frame with nothing changed reuses the last one.</summary>
    internal (Rect2 Bounds, int Focus, int Scroll, int? Hover) PaintKey => (Bounds, Focus, Scroll, Hover);

    internal float HeightAt( int index ) => entries[index].Actionable ? RowHeight : 8;

    internal bool Available( int index ) => available( entries[index] );

    /// <summary>The height of the whole rows that fit from the top in <paramref name="limit"/>, so a scrolling panel ends on a row.</summary>
    internal float RowsHeight( float limit )
    {
        var used = 0f;
        for ( var row = 0; row < Count && used + HeightAt( row ) <= limit; row++ )
        {
            used += HeightAt( row );
        }

        return used;
    }

    internal int VisibleRows
    {
        get
        {
            var room = Bounds.Height - header - footer;
            var used = 0f;
            var count = 0;
            for ( var row = Scroll; row < Count && used + HeightAt( row ) <= room; row++ )
            {
                used += HeightAt( row );
                count++;
            }

            return count;
        }
    }

    internal int LastOffset
    {
        get
        {
            var room = Bounds.Height - header - footer;
            var used = 0f;
            var offset = Count;
            while ( offset > 0 && used + HeightAt( offset - 1 ) <= room )
            {
                used += HeightAt( --offset );
            }

            return offset;
        }
    }

    /// <summary>Places the panel, keeps its current row on an available one and in view.</summary>
    internal void Place( Rect2 bounds )
    {
        Bounds = bounds;
        Focus = Math.Clamp( Focus, 0, Math.Max( 0, Count - 1 ) );
        if ( Count > 0 && !Available( Focus ) )
        {
            Focus = Math.Max( 0, Enumerable
                .Range( 0, Count )
                .FirstOrDefault( Available, -1 ) );
        }

        EnsureVisible( );
    }

    internal void EnsureVisible( )
    {
        Scroll = Math.Clamp( Scroll, 0, LastOffset );
        if ( Focus < Scroll )
        {
            Scroll = Focus;
        }

        while ( Focus >= Scroll + VisibleRows && Scroll < LastOffset )
        {
            Scroll++;
        }
    }

    /// <summary>A row's bounds as drawn, scrolled; a row scrolled out of view is placed just beyond the rows shown.</summary>
    internal Rect2 RowBounds( int index )
    {
        var top = Bounds.Top + header;
        for ( var row = Scroll; row < index && row < Count; row++ )
        {
            top += HeightAt( row );
        }

        for ( var row = index; row < Scroll; row++ )
        {
            top -= HeightAt( row );
        }

        return new( Bounds.Left, top, Bounds.Right, top + HeightAt( index ) );
    }

    /// <summary>The actionable row under a point, among the rows shown, or null.</summary>
    internal int? RowAt( Point2 point )
    {
        if ( !Bounds.Contains( point ) )
        {
            return null;
        }

        var y = point.Y - Bounds.Top - header;
        for ( var row = Scroll; row < Count && row < Scroll + VisibleRows; row++ )
        {
            if ( y >= 0 && y < HeightAt( row ) )
            {
                return entries[row].Actionable ? row : null;
            }

            y -= HeightAt( row );
        }

        return null;
    }

    /// <summary>
    /// The wheel scrolls by whole rows, the panel keeping its own fraction of a step; the current row stays among the rows shown. Says
    /// whether the current row moved.
    /// </summary>
    internal bool Wheel( Scrolled input )
    {
        Scroll = Math.Clamp( Scroll - _wheel.Take( input ), 0, LastOffset );
        var shown = Enumerable
            .Range( Scroll, Math.Min( VisibleRows, Count - Scroll ) )
            .Where( Available )
            .ToArray( );

        if ( shown.Length == 0 || shown.Contains( Focus ) )
        {
            return false;
        }

        Focus = shown.MinBy( row => Math.Abs( row - Focus ) );

        return true;
    }

    /// <summary>
    /// Moves the current row for a navigation key: up and down wrap, Home, End and the page keys stop at the ends, and separators and
    /// unavailable rows are passed over. Returns false for any other key.
    /// </summary>
    internal bool Navigate( KeyEvent key )
    {
        if ( Count == 0 )
        {
            return false;
        }

        var back = key.Key is KeyCode.ArrowUp or KeyCode.PageUp or KeyCode.End || key.Key == KeyCode.Tab && key.Mods.HasFlag( Modifiers.Shift );
        var wrap = key.Key is KeyCode.ArrowUp or KeyCode.ArrowDown or KeyCode.Tab;
        if ( key.Key is KeyCode.Home or KeyCode.End )
        {
            Focus = key.Key == KeyCode.Home ? 0 : Count - 1;
        }
        else if ( wrap || key.Key is KeyCode.PageDown or KeyCode.PageUp )
        {
            var delta = (wrap ? 1 : VisibleRows) * (back ? -1 : 1);
            Focus = wrap ? ((Focus + delta) % Count + Count) % Count : Math.Clamp( Focus + delta, 0, Count - 1 );
        }
        else
        {
            return false;
        }

        Focus = NearestAvailable( Focus, back ? -1 : 1, wrap );
        EnsureVisible( );

        return true;
    }

    private int NearestAvailable( int start, int step, bool wrap )
    {
        var row = start;
        for ( var visited = 0; visited < Count; visited++ )
        {
            if ( Available( row ) )
            {
                return row;
            }

            var next = row + step;
            if ( next < 0 || next >= Count )
            {
                if ( wrap )
                {
                    next = (next + Count) % Count;
                }
                else
                {
                    step = -step;
                    next = start + step;
                }
            }

            row = Math.Clamp( next, 0, Count - 1 );
        }

        return start;
    }
}
