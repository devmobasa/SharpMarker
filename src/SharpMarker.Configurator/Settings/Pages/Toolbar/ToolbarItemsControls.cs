using System.Collections.Immutable;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// The controls of the Toolbar items card: a grid of every toolbar item against the layouts, grouped as the overlay's Customize menu groups
/// them, with a check box where the layout has the item and a muted dash where it does not; the order of the tools, with Restore built-in
/// order; and a note for ids in the file that no item has. Ids the file holds that no item matches are never dropped: every edit here
/// keeps them.
/// </summary>
internal sealed class ToolbarItemsControls
{
    private const double RowGap = 8;

    private static double HeadingFontSize => CompanionTheme.Type.Caption.Size;

    private const double HeadingLetterSpacing = 0.6;

    private const double HeadingHeight = 28;

    private readonly ConfiguratorText _text;

    private readonly Func<ToolbarConfig> _toolbar;

    private readonly Action<Func<ToolbarConfig, ToolbarConfig>> _change;

    private readonly Action<string, JsonNode?> _edit;

    private readonly ToolbarGridColumns _columns;

    private readonly TextBlock _summary = new( )
    {
        Foreground = CompanionTheme.Brushes.TextMuted,
        VerticalAlignment = VerticalAlignment.Center,
        TextWrapping = TextWrapping.Wrap
    };

    private readonly StackPanel _grid = new( );

    private readonly TextBlock _unknown = new( )
    {
        Name = ToolbarNames.Unknown,
        Foreground = CompanionTheme.Brushes.Warning.Foreground,
        FontSize = CompanionTheme.Type.Description.Size,
        TextWrapping = TextWrapping.Wrap,
        IsVisible = false
    };

    private readonly Dictionary<(string Id, ToolbarLayout Layout), CheckBox> _cells = [];

    private readonly Dictionary<string, Button> _labels = [];

    private string _builtFor = "";

    /// <param name="toolbar">The toolbar settings as the draft holds them now.</param>
    /// <param name="change">Applies an edit to the toolbar settings of the draft.</param>
    /// <param name="edit">Writes one toolbar setting that is not part of the grid, by its key, into the draft.</param>
    internal ToolbarItemsControls( ConfiguratorText text, Func<ToolbarConfig> toolbar,
        Action<Func<ToolbarConfig, ToolbarConfig>> change, Action<string, JsonNode?> edit )
    {
        _text = text;
        _columns = new ToolbarGridColumns( ToolbarNames.ItemsPrefix, text );
        _toolbar = toolbar;
        _change = change;
        _edit = edit;
        ShowAll = Action( ToolbarNames.ShowAll, text.ToolbarLayouts.ShowAll, ShowAllItems );
        Restore = Action( ToolbarNames.Restore, text.ToolbarLayouts.RestoreOrder, RestoreOrder );
        Restore.Width = SettingsTheme.ControlWidth;
        Order = new ListEditor( _text.Controls, ToolbarNames.OrderList, text.ToolbarLayouts.NoTools, LabelOf, ReorderTools, removable: false );
        Visibility = Summary( );
        ItemsGrid = new Border { BorderBrush = CompanionTheme.Brushes.BorderMuted, Child = _grid };
        Show( toolbar( ) );
    }

    /// <summary>The Visible items row's control: which items are hidden, and Show all.</summary>
    internal Grid Visibility { get; }

    internal Button ShowAll { get; }

    internal Button Restore { get; }

    internal ListEditor Order { get; }

    internal string DescribeOrder( ToolbarConfig toolbar ) => _text.Controls.List( ToolIds( toolbar ).Select( LabelOf ) );

    /// <summary>The items grid, as a full-width block under the Visible items row.</summary>
    internal Border ItemsGrid { get; }

    /// <summary>The unknown-ids note, shown under the order list.</summary>
    internal Control UnknownNote => _unknown;

    /// <summary>Brings every control up to date with the toolbar settings; the grid's rows are rebuilt only when the order of items changed.</summary>
    internal void Show( ToolbarConfig toolbar )
    {
        BuildRows( toolbar );
        _columns.Show( toolbar.Layout, ( ) => ShowCells( toolbar ) );
        ShowSummary( toolbar );
        ShowOrder( toolbar );
        ShowUnknown( toolbar );
    }

    private static Button Action( string name, string text, Action click )
    {
        var button = new Button
        {
            Name = name,
            Content = text,
            Theme = CompanionTheme.Kit.SecondaryButton,
            Height = SettingsTheme.ControlHeight,
            HorizontalAlignment = HorizontalAlignment.Right
        };

        AutomationProperties.SetName( button, text );
        button.Click += ( _, _ ) => click( );

        return button;
    }

    private Grid Summary( )
    {
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ), ColumnSpacing = RowGap, Width = SettingsTheme.ControlWidth };
        row.Children.Add( _summary );
        Grid.SetColumn( ShowAll, 1 );
        row.Children.Add( ShowAll );

        return row;
    }

    private void BuildRows( ToolbarConfig toolbar )
    {
        var groups = ToolbarCatalog.EveryLayoutGroups( toolbar );
        var built = string.Join( ',', groups.SelectMany( group => group.Names ) );
        if ( built == _builtFor )
        {
            return;
        }

        _builtFor = built;
        _columns.Clear( );
        _cells.Clear( );
        _labels.Clear( );
        _grid.Children.Clear( );
        _grid.Children.Add( _columns.Header( ) );
        foreach ( var group in groups )
        {
            _grid.Children.Add( HeadingRow( _text.ToolbarLayouts.Groups[group.Id] ) );
            foreach ( var name in group.Names )
            {
                _grid.Children.Add( ItemRow( name ) );
            }
        }
    }

    private Border HeadingRow( string title )
    {
        var text = new TextBlock
        {
            Text = title.ToUpperInvariant( ),
            FontSize = HeadingFontSize,
            FontWeight = CompanionTheme.Type.BodyStrong.Weight,
            LetterSpacing = HeadingLetterSpacing,
            Foreground = CompanionTheme.Brushes.TextMuted
        };

        AutomationProperties.SetName( text, title );
        var row = _columns.Row( text, _ => null );
        row.MinHeight = HeadingHeight;

        return row;
    }

    private Border ItemRow( string name )
    {
        var id = ToolbarCatalog.IdOf( name );
        var label = LabelOf( name );
        var key = ToolbarNames.ItemRow( id );

        var button = ToolbarGridColumns.RowLabel( key, label, _text.ToolbarLayouts.EveryLayout( label ),
            ( ) => _change( toolbar => toolbar.WithItemRowToggled( id ) ) );
        _labels[id] = button;

        return _columns.Row( button, layout => Cell( id, key, label, layout ) );
    }

    private Control Cell( string id, string key, string label, ToolbarLayout layout )
    {
        var name = ToolbarNames.Cell( key, layout );
        if ( !ToolbarCatalog.InLayout( layout, id ) )
        {
            return _columns.Absent( ToolbarNames.Absent( name ), _text.ToolbarLayouts.NotInLayout( label, _text.ConfigurationChoices.ToolbarLayouts[layout] ) );
        }

        var caption = _text.ToolbarLayouts.InLayout( label, _text.ConfigurationChoices.ToolbarLayouts[layout] );
        var cell = _columns.Box( name, caption, shown => _change( toolbar => toolbar.WithItemShownIn( layout, id, shown ) ) );
        _cells[(id, layout)] = cell;

        return cell;
    }

    private void ShowCells( ToolbarConfig toolbar )
    {
        foreach ( var ((id, layout), cell) in _cells )
        {
            cell.IsChecked = toolbar.ShownIn( layout, id );
        }

        foreach ( var (id, label) in _labels )
        {
            _columns.ShowToggle( label, toolbar.ShownEverywhere( id ) );
        }
    }

    private void ShowSummary( ToolbarConfig toolbar )
    {
        _summary.Text = ToolbarGridModel.Summary( toolbar, _text );
        ShowAll.IsEnabled = ToolbarGridModel.HasHiddenItems( toolbar );
    }

    private void ShowOrder( ToolbarConfig toolbar )
    {
        Order.Show( ToolIds( toolbar ) );
        Restore.IsEnabled = toolbar.ItemOrder.Any( id => ToolbarCatalog.IsKnown( id ) );
    }

    private void ShowUnknown( ToolbarConfig toolbar )
    {
        var hidden = ToolbarConfig
            .GridLayouts
            .SelectMany( layout => toolbar.HiddenIn( layout ) );

        var unknown = ToolbarCatalog
            .Unknown( hidden.Concat( toolbar.ItemOrder ) )
            .Distinct( )
            .ToArray( );

        _unknown.IsVisible = unknown.Length > 0;
        _unknown.Text = unknown.Length == 0 ? "" : _text.ToolbarLayouts.UnknownItems( _text.Controls.List( unknown ) );
    }

    /// <summary>The name the toolbar gives the item: the Polygon button is the Shapes fly-out wherever a layout has one.</summary>
    private string LabelOf( string name ) =>
        name == CommandNames.EnterPolygonMode ? _text.ToolbarLayouts.Shapes : _text.Commands.Entries[new CommandId( ToolbarCatalog.IdOf( name ) )].Label;

    private static ImmutableArray<string> ToolIds( ToolbarConfig toolbar ) =>
        [.. ToolbarCatalog.EveryLayoutGroups( toolbar )[0].Names.Select( ToolbarCatalog.IdOf )];

    private void ShowAllItems( )
    {
        _change( toolbar => toolbar.WithAllItemsShown( ) );
        ShowAll.Focus( );
    }

    private void RestoreOrder( )
    {
        var toolbar = _toolbar( );
        _edit( LocalNames.ItemOrder, Array( toolbar.ItemOrder.Where( id => !ToolbarCatalog.IsKnown( id ) ) ) );
        Restore.Focus( );
    }

    /// <summary>The tools in a new order: written first, then every other id the file held; the built-in order writes nothing of its own.</summary>
    private void ReorderTools( ImmutableArray<string> tools )
    {
        var toolbar = _toolbar( );
        var others = toolbar.ItemOrder.Where( id => !tools.Contains( id ) );
        var builtIn = ToolbarCatalog
            .EveryLayoutTools( )
            .Select( ToolbarCatalog.IdOf );

        var order = tools.SequenceEqual( builtIn ) ? others : tools.Concat( others );
        _edit( LocalNames.ItemOrder, Array( order ) );
    }

    private static JsonArray Array( IEnumerable<string> ids ) => new( [.. ids.Select( id => ( JsonNode? ) JsonValue.Create( id ) )] );
}

file static class LocalNames
{
    internal const string ItemOrder = "itemOrder";
}
