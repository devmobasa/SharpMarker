using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Widgets;

public partial class WidgetSurface
{
    /// <summary>
    /// The arrow keys inside a grid row (a <see cref="Row"/> marked <see cref="Row.Grid"/> in a list): left and right move along the row,
    /// up and down move to the same column of the nearest grid row above or below, skipping cells that take no focus and rows without
    /// controls, such as headings. A row of other controls ends the grid, so two grids in one list stay apart. With no grid row that way,
    /// the focus leaves the grid for the next or previous control in the normal order. Null when the focus is not in a grid row.
    /// </summary>
    private int? GridTarget( (Widget Widget, int Row)[] boxes, int index, KeyEvent key )
    {
        if ( index < 0 || _root is not List list || key.Mods.HasFlag( Modifiers.Shift ) || list.Items[boxes[index].Row] is not Row { Grid: true } line )
        {
            return null;
        }

        return key.Key switch
        {
            KeyCode.ArrowLeft => AlongRow( boxes, index, -1 ),
            KeyCode.ArrowRight => AlongRow( boxes, index, 1 ),
            KeyCode.ArrowUp => AcrossRows( boxes, index, list, line, -1 ),
            KeyCode.ArrowDown => AcrossRows( boxes, index, list, line, 1 ),
            _ => null
        };
    }

    /// <summary>The neighbour in the same row, or the control itself at the row's end.</summary>
    private static int AlongRow( (Widget Widget, int Row)[] boxes, int index, int step )
    {
        var next = index + step;

        return next >= 0 && next < boxes.Length && boxes[next].Row == boxes[index].Row ? next : index;
    }

    private static int AcrossRows( (Widget Widget, int Row)[] boxes, int index, List list, Row line, int step )
    {
        var column = ColumnOf( line, boxes[index].Widget.Id );
        for ( var row = boxes[index].Row + step; row >= 0 && row < list.Items.Length; row += step )
        {
            if ( list.Items[row] is Row { Grid: true } other )
            {
                if ( NearestInRow( boxes, row, other, column ) is { } found )
                {
                    return found;
                }
            }
            else if ( boxes.Any( box => box.Row == row ) )
            {
                break;
            }
        }

        return LeaveGrid( boxes, boxes[index].Row, step );
    }

    /// <summary>The focusable control of the grid row whose column is closest to <paramref name="column" />; a tie goes to a checkbox.</summary>
    private static int? NearestInRow( (Widget Widget, int Row)[] boxes, int row, Row line, int column )
    {
        int? nearest = null;
        var best = int.MaxValue;
        for ( var index = 0; index < boxes.Length; index++ )
        {
            if ( boxes[index].Row != row )
            {
                continue;
            }

            var score = DistanceScore( line, boxes[index].Widget, column );
            if ( score < best )
            {
                nearest = index;
                best = score;
            }
        }

        return nearest;
    }

    /// <summary>Columns apart, doubled, plus one when the control is not a checkbox, so a tie goes to the checkbox.</summary>
    private static int DistanceScore( Row line, Widget widget, int column ) =>
        Math.Abs( ColumnOf( line, widget.Id ) - column ) * 2 + (widget is Toggle ? 0 : 1);

    private static int ColumnOf( Row line, string id )
    {
        for ( var column = 0; column < line.Items.Length; column++ )
        {
            if ( line.Items[column].Id == id )
            {
                return column;
            }
        }

        return -1;
    }

    /// <summary>The first control after the row, or the last one before it; the ends wrap, as the normal order does.</summary>
    private static int LeaveGrid( (Widget Widget, int Row)[] boxes, int row, int step )
    {
        var found = step > 0 ? Array.FindIndex( boxes, box => box.Row > row ) : Array.FindLastIndex( boxes, box => box.Row < row );

        return found >= 0 ? found : step > 0 ? 0 : boxes.Length - 1;
    }
}
