using Avalonia.Controls;
using Avalonia.VisualTree;

namespace SharpMarker.Configurator;

/// <summary>Focuses a setting's editor, including the editable template part of a numeric control.</summary>
internal static class SettingFocus
{
    internal static bool FocusRow( Control control, Control row )
    {
        if ( Focus( control ) )
        {
            return true;
        }

        row.Focusable = true;
        row.IsTabStop = false;

        return row.Focus( );
    }

    internal static bool Focus( Control control )
    {
        if ( control is ToolbarLayoutPicker layout )
        {
            return layout.FocusChoice( );
        }

        if ( control is ComboBox && control.GetVisualAncestors( ).OfType<SegmentedChoice>( ).FirstOrDefault( ) is { } choice )
        {
            return choice.FocusChoice( );
        }

        if ( control is NumericUpDown or ComboBox { IsEditable: true } )
        {
            var box = control.GetVisualDescendants( ).OfType<TextBox>( ).FirstOrDefault( );

            return box?.Focus( ) == true;
        }

        return control.Focus( );
    }
}
