using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>
/// The Toolbar page's two grids, as one build of the page has them: the items card, whose hidden items and item order rows share one set of
/// controls with the order editor, and the "Shown in each layout" card on the Appearance tab. Every edit goes through the window's paths to
/// the draft; the next build makes new cards.
/// </summary>
internal sealed class ToolbarCards
{
    private readonly ConfiguratorText _text;

    private readonly Func<ToolbarConfig> _toolbar;

    private readonly Action<Func<ToolbarConfig, ToolbarConfig>> _change;

    private readonly Action<string, JsonNode?> _edit;

    private ToolbarItemsControls? _items;

    private ToolbarLayoutsCard? _layouts;

    /// <param name="toolbar">The toolbar settings as the draft holds them now.</param>
    /// <param name="change">Applies an edit to the toolbar settings of the draft.</param>
    /// <param name="edit">Writes one toolbar setting that is not part of a grid, by its key, into the draft.</param>
    internal ToolbarCards( ConfiguratorText text, Func<ToolbarConfig> toolbar, Action<Func<ToolbarConfig, ToolbarConfig>> change,
        Action<string, JsonNode?> edit )
    {
        _text = text;
        _toolbar = toolbar;
        _change = change;
        _edit = edit;
    }

    private ToolbarItemsControls Items => _items ??= new ToolbarItemsControls( _text, _toolbar, _change, _edit );

    /// <summary>Toolbar › hidden items: a summary and Show all, with the items grid below.</summary>
    internal FieldParts VisibleItems( )
    {
        var items = Items;

        return new FieldParts( items.Visibility, items.ShowAll, _ => items.Show( _toolbar( ) ), DescribeVisibleItems, items.ItemsGrid );
    }

    /// <summary>Toolbar › item order: Restore built-in order, with the order editor of the tools below.</summary>
    internal FieldParts ToolOrder( )
    {
        var items = Items;
        var order = new StackPanel { Spacing = CompanionTheme.Unit };
        order.Children.Add( items.Order );
        order.Children.Add( items.UnknownNote );

        return new FieldParts( items.Restore, items.Restore, _ => items.Show( _toolbar( ) ), DescribeToolOrder, Block( order, CompanionTheme.Unit ) );
    }

    /// <summary>The "Shown in each layout" card, on the Appearance tab below its card: the five settings by layout, with its note below.</summary>
    internal void AddLayoutsCard( StackPanel page )
    {
        _layouts = new ToolbarLayoutsCard( _toolbar, _change, _text );
        page.Children.Add( SettingsLayout.CardTitle( _text.ToolbarLayouts.Title ) );
        page.Children.Add( SettingsLayout.Card( _layouts.Rows ) );
        page.Children.Add( SettingsLayout.Note( _text.ToolbarLayouts.Note ) );
    }

    /// <summary>Brings the layouts card up to date with the toolbar settings of the draft; the items rows follow as fields do.</summary>
    internal void ShowLayouts( ToolbarConfig toolbar ) => _layouts?.Show( toolbar );

    /// <summary>Reveals the layouts card or one of its rows by key; says whether this build has the card.</summary>
    internal bool RevealLayout( string key )
    {
        _layouts?.Reveal( key );

        return _layouts is not null;
    }

    /// <summary>Focuses Show all, as a reset of the hidden items from their row leaves the focus.</summary>
    internal void FocusShowAll( ) => _items?.ShowAll.Focus( );

    private string DescribeVisibleItems( JsonNode? value )
    {
        if ( ReferenceEquals( value, SettingsDefaults.DefaultOf( LocalNames.Toolbar, ToolbarLayoutSettings.ItemsKey ) ) )
        {
            return _text.ToolbarLayouts.DefaultHidden;
        }

        return ToolbarGridModel.Summary( _toolbar( ), _text );
    }

    private string DescribeToolOrder( JsonNode? value )
    {
        if ( ReferenceEquals( value, SettingsDefaults.DefaultOf( LocalNames.Toolbar, LocalNames.ItemOrder ) ) )
        {
            return _text.ToolbarLayouts.BuiltInOrder;
        }

        return Items.DescribeOrder( _toolbar( ) );
    }

    /// <summary>A full-width block under a row: no padding for blocks that draw their own rows.</summary>
    private static Border Block( Control content, double padding = 0 ) => new( )
    {
        Padding = new Thickness( 2 * CompanionTheme.Unit, padding ),
        BorderBrush = CompanionTheme.Brushes.BorderMuted,
        Child = content
    };
}

file static class LocalNames
{
    internal const string Toolbar = "toolbar";

    internal const string ItemOrder = "itemOrder";
}
