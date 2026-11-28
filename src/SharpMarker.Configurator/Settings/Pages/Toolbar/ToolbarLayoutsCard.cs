using System.Text.Json.Nodes;
using Avalonia.Automation;
using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// The Toolbar page's "Shown in each layout" card: a grid with the five on/off settings as rows and Simple, Regular and Advanced as
/// columns, each cell a plain check box. A row's name turns the whole row on or off. A row that differs from the defaults shows the
/// Modified marker and a reset to the default in every layout. Every edit goes through <c>change</c>, which updates the document, so the
/// grid is part of the draft like any other edit; the card holds no state of its own beyond the controls.
/// </summary>
internal sealed class ToolbarLayoutsCard
{
    private static readonly ToolbarConfig Defaults = new( );

    private readonly Func<ToolbarConfig> _toolbar;

    private readonly ConfiguratorText _text;

    private readonly Action<Func<ToolbarConfig, ToolbarConfig>> _change;

    private readonly ToolbarGridColumns _columns;

    private readonly StackPanel _rows = new( ) { Margin = new( StructureNames.DependentIndent, 0, 0, 0 ) };

    private readonly Dictionary<ToolbarLayoutSetting, GridLine> _lines = [];

    /// <param name="toolbar">The toolbar settings as the draft holds them now.</param>
    /// <param name="change">Applies an edit to the toolbar settings of the draft.</param>
    internal ToolbarLayoutsCard( Func<ToolbarConfig> toolbar, Action<Func<ToolbarConfig, ToolbarConfig>> change, ConfiguratorText text )
    {
        _text = text;
        _columns = new ToolbarGridColumns( ToolbarNames.LayoutsPrefix, text );
        _toolbar = toolbar;
        _change = change;
        BuildRows( );
        Show( toolbar( ) );
    }

    /// <summary>The card's rows, ready to sit in a <see cref="SettingsLayout.Card" />.</summary>
    internal StackPanel Rows => _rows;

    /// <summary>Brings every cell, marker and the current column up to date with the toolbar settings of the draft.</summary>
    internal void Show( ToolbarConfig toolbar )
    {
        _rows.Opacity = toolbar.Enabled ? 1 : StructureNames.InactiveOpacity;
        _columns.Show( toolbar.Layout, ( ) => ShowCells( toolbar ) );
        SettingsLayout.Separate( _rows );
    }

    /// <summary>Reveals the card (key <c>card</c>): its header. Any other key is a setting's JSON key and reveals that row.</summary>
    internal void Reveal( string key )
    {
        if ( key == ToolbarLayoutsSearch.CardKey )
        {
            var first = _lines.Values.First( );
            Highlight( ( Border ) _rows.Children[0], first.Label );

            return;
        }

        var line = _lines.Values.FirstOrDefault( candidate => candidate.Row.Key == key );
        if ( line is not null )
        {
            Highlight( line.Marker.Row!, line.Label );
        }
    }

    /// <summary>A row of the card as Changed settings shows it: on or off when it holds its default, else its value in each layout.</summary>
    internal static string Describe( LayoutSettingRow row, JsonNode? value, ToolbarConfig toolbar, ConfiguratorText text )
    {
        if ( ReferenceEquals( value, SettingsDefaults.DefaultOf( ToolbarLayoutSettings.Section, row.Key ) ) )
        {
            return value?.GetValue<bool>( ) == true ? text.Controls.On : text.Controls.Off;
        }

        var captions = ToolbarConfig.GridLayouts.Select( layout => text.ToolbarLayouts.InLayout(
            toolbar.ValueIn( layout, row.Setting ) ? text.Controls.On : text.Controls.Off, text.ConfigurationChoices.ToolbarLayouts[layout] ) );

        return text.Controls.List( captions );
    }

    private static void Highlight( Border row, Control control )
    {
        PageScroll.BringIntoView( row );
        control.Focus( );
        RowSpotlight.Show( row );
    }

    /// <summary>The rows below the layouts' header. The switch they need is named once, on the first row, as other cards name it.</summary>
    private void BuildRows( )
    {
        _rows.Children.Add( _columns.Header( ) );
        var noted = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var row in ToolbarLayoutSettings.Rows )
        {
            _rows.Children.Add( Line( row, noted ) );
        }
    }

    /// <param name="noted">The switches an earlier row already named.</param>
    private Border Line( LayoutSettingRow row, HashSet<string> noted )
    {
        var caption = row.Label( _text.ToolbarLayouts );
        var label = ToolbarGridColumns.RowLabel( ToolbarNames.LayoutRow( row.Key ), caption,
            _text.ToolbarLayouts.EveryLayout( caption ), ( ) => ToggleRow( row ) );
        AutomationProperties.SetHelpText( label, row.Description( _text ) );
        var labels = SettingsLayout.Labels( row.Label( _text.ToolbarLayouts ), "" );
        labels.Children[0] = label;
        var parent = SettingsCatalog.Structure( ToolbarLayoutSettings.Section, row.Key ).Requires;
        if ( parent is not null && noted.Add( parent ) )
        {
            labels.Children.Add( SettingsLayout.Note( _text.Structure.UsedWhen( SettingsCatalog.Caption( parent, _text ) ) ) );
        }

        var cells = new Dictionary<ToolbarLayout, CheckBox>( );
        var marker = new SettingMarker( _text.Controls, ToolbarNames.LayoutRow( row.Key ), caption, DefaultText( row ),
            ( ) => ResetRow( row, label ), ToolbarLayoutSettings.Section + "." + row.Key );
        var line = _columns.Row( marker.Beside( labels ), layout => Cell( row, layout, cells ) );
        marker.Row = line;
        _lines[row.Setting] = new GridLine( row, label, marker, cells );

        return line;
    }

    private CheckBox Cell( LayoutSettingRow row, ToolbarLayout layout, Dictionary<ToolbarLayout, CheckBox> cells )
    {
        var name = ToolbarNames.Cell( ToolbarNames.LayoutRow( row.Key ), layout );
        var caption = _text.ToolbarLayouts.InLayout( row.Label( _text.ToolbarLayouts ), _text.ConfigurationChoices.ToolbarLayouts[layout] );
        var cell = _columns.Box( name, caption, value => _change( toolbar => toolbar.WithValueIn( layout, row.Setting, value ) ) );
        cells[layout] = cell;

        return cell;
    }

    private void ShowCells( ToolbarConfig toolbar )
    {
        foreach ( var (setting, line) in _lines )
        {
            foreach ( var (layout, cell) in line.Cells )
            {
                cell.IsChecked = toolbar.ValueIn( layout, setting );
            }

            _columns.ShowToggle( line.Label, toolbar.OnEverywhere( setting ) );
            line.Marker.Show( ToolbarGridModel.IsRowModified( toolbar, line.Row ) );
        }
    }

    private void ToggleRow( LayoutSettingRow row ) => _change( toolbar => toolbar.WithRowToggled( row.Setting ) );

    private void ResetRow( LayoutSettingRow row, Button label )
    {
        _change( toolbar => toolbar.WithValueEverywhere( row.Setting, Defaults.Shared( row.Setting ) ) );
        label.Focus( );
    }

    private string DefaultText( LayoutSettingRow row ) => Defaults.Shared( row.Setting ) ? _text.Controls.On : _text.Controls.Off;

    /// <summary>One row of the grid: its setting, the name button, the marker and the check box of each layout.</summary>
    private sealed record GridLine( LayoutSettingRow Row, Button Label, SettingMarker Marker, Dictionary<ToolbarLayout, CheckBox> Cells );
}
