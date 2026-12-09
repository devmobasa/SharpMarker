using System.Text.Json.Nodes;
using Avalonia.Controls;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>Bringing the page up to date with the draft: its controls, its markers and counts, and revealing one of its settings.</summary>
internal sealed partial class GeneratedSettingsPage
{
    /// <summary>
    /// Shows the draft in the page's controls while the window's quiet update is set: every control when <paramref name="changed"/> says
    /// the section changed, as a plain control shows only its own setting, and otherwise only the fields with a show of their own, which can
    /// draw other sections, as a position picker draws the other chrome, and compare what they show themselves.
    /// </summary>
    internal void ShowFields( ConfigSnapshot snapshot, bool changed )
    {
        foreach ( var (key, row) in _rows )
        {
            if ( row.Show is not null || changed )
            {
                ShowField( row, snapshot.Value( Section, key ) );
            }
        }
    }

    /// <summary>One setting's control, as when it loses the focus: a text box that had it may still hold text the draft normalized.</summary>
    internal void RefreshField( string key )
    {
        if ( !_rows.TryGetValue( key, out var row ) )
        {
            return;
        }

        _host.Quiet.Run( ( ) => ShowField( row, _host.Snapshot( ).Value( Section, key ) ) );
    }

    private static void ShowField( SettingRow row, JsonNode? value )
    {
        if ( row.Show is { } show )
        {
            show( value );

            return;
        }

        switch ( row.Primary )
        {
            case NumericUpDown number:
                number.Value = BasicFields.Parse( value! );

                break;
            case CheckBox check:
                check.IsChecked = value?.GetValue<bool>( ) == true;

                break;
            case ComboBox combo:
                combo.SelectedItem = value!.GetValue<string>( );

                break;
            case TextBox { IsFocused: false } text:
                text.Text = value is JsonArray array
                    ? string.Join( '\n', array.Select( item => item!.GetValue<string>( ) ) )
                    : value?.GetValue<string>( ) ?? "";

                break;
        }
    }

    /// <summary>Shows the dot and reset button on the rows that differ from their defaults.</summary>
    private void RefreshMarkers( ConfigSnapshot snapshot )
    {
        foreach ( var (key, row) in _rows )
        {
            row.Marker.Show( SettingsDefaults.IsModified( snapshot, Section, key ) );
        }
    }

    /// <summary>Each folded card and each tab counts its changed settings, as the sidebar counts a section's.</summary>
    internal void RefreshCounts( SettingsChangeSummary changes )
    {
        RefreshCardCounts( changes );
        RefreshTabCounts( changes );
    }

    /// <summary>
    /// Opens a setting's card and tab, scrolls its row into view, focuses its control and spotlights the row; says whether its control took
    /// the focus. A key without a row reveals nothing.
    /// </summary>
    private bool RevealSetting( string key )
    {
        if ( !_rows.TryGetValue( key, out var setting ) || setting.Marker.Row is not { } row )
        {
            return false;
        }

        OpenSettingCard( key );
        var target = setting.Primary is ToolbarLayoutPicker picker ? picker : ( Control ) row;
        PageScroll.BringIntoView( target );
        var focused = SettingFocus.FocusRow( setting.Primary, row );
        RowSpotlight.Show( target );

        return focused;
    }
}
