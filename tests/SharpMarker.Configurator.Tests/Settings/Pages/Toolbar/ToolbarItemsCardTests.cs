using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Toolbar page's items card: a grid of items by layout, the order of the tools, and the ids the file keeps.</summary>
public sealed class ToolbarItemsCardTests
{
    private const string Pen = CommandIds.ToolPen;

    private static T Find<T>( Window window, string name ) where T : Control => AboutWindowTests.Find<T>( window, name );

    private static CheckBox Cell( Window window, string id, ToolbarLayout layout ) =>
        Find<CheckBox>( window, ToolbarNames.Cell( ToolbarNames.ItemRow( id ), layout ) );

    private static Button Label( Window window, string id ) => Find<Button>( window, ToolbarNames.ItemRow( id ) );

    private static string Summary( Window window ) => Find<Button>( window, ToolbarNames.ShowAll )
        .GetVisualParent( )!
        .GetVisualChildren( ).OfType<TextBlock>( )
        .First( ).Text!;

    private static string[] Own( ConfigurationDocument document, ToolbarLayout layout ) =>
        [.. document.Config.Toolbar.HiddenOverrideOf( layout )!.Value.Order( )];

    [AvaloniaFact]
    public async Task TheGridHasACheckBoxWhereALayoutHasTheItemAndADashWhereItDoesNot( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );

            var boxes = window
                .GetVisualDescendants( )
                .OfType<CheckBox>( )
                .Count( check => check.Name?.StartsWith( ToolbarNames.ItemsPrefix, StringComparison.Ordinal ) == true );

            Assert.Equal( 13 + 19 + 23, boxes );
            Assert.True( Cell( window, CommandIds.ToolPen, ToolbarLayout.Simple ).IsChecked );
            Assert.Equal( "Pen tool in Simple", AutomationProperties.GetName( Cell( window, CommandIds.ToolPen, ToolbarLayout.Simple ) ) );
            Assert.Equal( "Pen tool in every layout", AutomationProperties.GetName( Label( window, CommandIds.ToolPen ) ) );
            Assert.Equal( "Shapes in Advanced", AutomationProperties.GetName( Cell( window, CommandIds.ToolPolygon, ToolbarLayout.Advanced ) ) );
            Assert.True( Cell( window, CommandIds.ToolRectangle, ToolbarLayout.Advanced ).IsChecked );

            var dash = Find<TextBlock>( window, ToolbarNames.Absent( ToolbarNames.Cell( ToolbarNames.ItemRow( CommandIds.ToolRectangle ),
                ToolbarLayout.Simple ) ) );
            Assert.Equal( "—", dash.Text );
            Assert.False( dash.Focusable );
            Assert.Equal( "Rectangle tool is not in Simple", AutomationProperties.GetName( dash ) );
            Assert.Throws<InvalidOperationException>( ( ) => Cell( window, CommandIds.ToolRectangle, ToolbarLayout.Simple ) );
            Assert.Throws<InvalidOperationException>( ( ) => Cell( window, CommandIds.ToolRectangle, ToolbarLayout.Regular ) );
            Assert.Equal( ["TOOLS", "HISTORY", "WINDOW"], Headings( window ) );
            await Task.CompletedTask;
        } );
    }

    private static string[] Headings( Window window ) =>
    [
        .. window
            .GetVisualDescendants( )
            .OfType<TextBlock>( )
            .Select( text => text.Text )
            .OfType<string>( )
            .Where( text => text is "TOOLS" or "HISTORY" or "WINDOW" )
    ];

    [AvaloniaFact]
    public async Task ACellHidesAnItemInOneLayoutAndKeepsTheOtherIds( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with { Toolbar = config.Toolbar with { HiddenItems = ["removed.in.a.later.build"] } } );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );

            Cell( window, CommandIds.ToolPen, ToolbarLayout.Simple ).IsChecked = false;

            Assert.Equal( ["removed.in.a.later.build", Pen], Own( document, ToolbarLayout.Simple ).Order( ) );
            Assert.Equal( ["removed.in.a.later.build"], document.Config.Toolbar.HiddenItems );
            Assert.Null( document.Config.Toolbar.HiddenOverrideOf( ToolbarLayout.Regular ) );
            Assert.True( Cell( window, CommandIds.ToolPen, ToolbarLayout.Regular ).IsChecked );
            Assert.Equal( "1 hidden in Simple", Summary( window ) );

            Cell( window, CommandIds.ToolPen, ToolbarLayout.Simple ).IsChecked = true;

            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            Assert.Equal( "None hidden", Summary( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task AnItemOnlyOneLayoutHasIsHiddenForEveryLayoutAndTheSummaryNamesTheLayouts( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );

            Cell( window, CommandIds.ToolRectangle, ToolbarLayout.Advanced ).IsChecked = false;

            Assert.Equal( ["tool.rectangle"], document.Config.Toolbar.HiddenItems );
            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            Assert.Equal( "1 hidden in Advanced", Summary( window ) );

            Cell( window, CommandIds.ToolPen, ToolbarLayout.Simple ).IsChecked = false;

            Assert.Equal( "Hidden in several layouts", Summary( window ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheItemNameShowsItEverywhereUnlessEveryLayoutShowsItAndThenHidesIt( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            Assert.Equal( "Turn off in every layout", ( string ) ToolTip.GetTip( Label( window, CommandIds.ToolPen ) )! );

            AboutWindowTests.Click( Label( window, CommandIds.ToolPen ) );

            Assert.Equal( [Pen], document.Config.Toolbar.HiddenItems );
            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            Assert.All( new[] { ToolbarLayout.Simple, ToolbarLayout.Regular, ToolbarLayout.Advanced }, layout =>
                Assert.False( Cell( window, CommandIds.ToolPen, layout ).IsChecked ) );
            Assert.Equal( "Turn on in every layout", ( string ) ToolTip.GetTip( Label( window, CommandIds.ToolPen ) )! );

            Cell( window, CommandIds.ToolPen, ToolbarLayout.Regular ).IsChecked = true;
            AboutWindowTests.Click( Label( window, CommandIds.ToolPen ) );

            Assert.Empty( document.Config.Toolbar.HiddenItems );
            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ShowAllShowsEveryItemInEveryLayoutKeepsTheIdsNoItemHasAndSaysSo( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with
            {
                Toolbar = config.Toolbar with { HiddenItems = [Pen, "mystery.item"], ItemOrder = ["mystery.order"] }
            } );

            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            document.Update( config => config with { Toolbar = config.Toolbar.WithItemShownIn( ToolbarLayout.Simple, "tool.text", false ) } );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            var note = Find<TextBlock>( window, ToolbarNames.Unknown );
            var showAll = Find<Button>( window, ToolbarNames.ShowAll );
            Assert.True( showAll.IsEnabled );
            Assert.True( note.IsVisible );
            Assert.Contains( "mystery.item", note.Text, StringComparison.Ordinal );
            Assert.Contains( "mystery.order", note.Text, StringComparison.Ordinal );

            AboutWindowTests.Click( showAll );

            Assert.Equal( ["mystery.item"], document.Config.Toolbar.HiddenItems );
            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            Assert.True( Cell( window, CommandIds.ToolPen, ToolbarLayout.Simple ).IsChecked );
            Assert.True( Cell( window, CommandIds.ToolText, ToolbarLayout.Simple ).IsChecked );
            Assert.False( showAll.IsEnabled );
            Assert.True( note.IsVisible );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheOrderEditorListsEveryLayoutsToolsWhichTheLayoutSettingDoesNotChange( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            var list = Find<ListEditor>( window, ToolbarNames.OrderList );
            var advanced = ToolbarCatalog.LayoutTools( ToolbarLayout.Advanced ).Select( ToolbarCatalog.IdOf );
            Assert.Equal( 18, list.Items.Length );
            Assert.Equal( advanced, list.Items );

            Find<ComboBox>( window, FieldNames.Of( ToolbarLayoutSettings.Section, "layout" ) ).SelectedItem = "Simple";

            Assert.Equal( advanced, list.Items );
            Assert.Equal( "tool.rectangle", list.Items[12] );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheOrderEditorMovesToolsWritesTheOrderAndRestoresTheBuiltInOne( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with { Toolbar = config.Toolbar with { ItemOrder = ["history.keep.me"] } } );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            var list = Find<ListEditor>( window, ToolbarNames.OrderList );
            var restore = Find<Button>( window, ToolbarNames.Restore );
            Assert.Equal( "Restore built-in order", restore.Content );
            Assert.False( restore.IsEnabled );
            Assert.Equal( "Select tool", AboutWindowTests.Find<TextBlock>( list,
                ListEditor.PartName( ToolbarNames.OrderList, ListEditor.ItemInfix, 0 ) ).Text );

            AboutWindowTests.Click( list.Find( ListEditor.DownInfix, 0 )! );

            var order = document.Config.Toolbar.ItemOrder;
            Assert.Equal( ["tool.pen", "tool.select"], order.Take( 2 ) );
            Assert.Equal( "history.keep.me", order[^1] );
            Assert.True( restore.IsEnabled );
            Assert.Equal( "Pen tool", AboutWindowTests.Find<TextBlock>( list, ListEditor.PartName( ToolbarNames.OrderList, ListEditor.ItemInfix, 0 ) ).Text );

            AboutWindowTests.Click( list.Find( ListEditor.UpInfix, 1 )! );

            Assert.Equal( ["history.keep.me"], document.Config.Toolbar.ItemOrder );

            AboutWindowTests.Click( list.Find( ListEditor.DownInfix, 0 )! );
            AboutWindowTests.Click( restore );

            Assert.Equal( ["history.keep.me"], document.Config.Toolbar.ItemOrder );
            Assert.Equal( "tool.select", ToolbarCatalog.IdOf( ToolbarCatalog.EveryLayoutGroups( document.Config.Toolbar )[0].Names[0] ) );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task TheResetClearsEveryLayoutsListAndReloadsRefreshTheGrid( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            var reset = Find<Button>( window, FieldNames.Reset( ToolbarNames.ShowAll ) );
            Assert.False( reset.IsVisible );

            Cell( window, CommandIds.ToolPen, ToolbarLayout.Simple ).IsChecked = false;

            Assert.True( reset.IsVisible );
            Assert.True( Find<Control>( window, FieldNames.Modified( ToolbarNames.ShowAll ) ).IsVisible );
            Assert.Equal( "Reset to default: none hidden", ( string ) ToolTip.GetTip( reset )! );

            AboutWindowTests.Click( reset );
            SettingsWindowTests.EndFrame( );

            Assert.Empty( document.Config.Toolbar.HiddenItems );
            Assert.Null( document.Config.Toolbar.LayoutOverrides );
            Assert.True( Cell( window, CommandIds.ToolPen, ToolbarLayout.Simple ).IsChecked );
            Assert.False( reset.IsVisible );

            document.Update( config => config with { Toolbar = config.Toolbar.WithItemShownIn( ToolbarLayout.Advanced, "tool.text", false ) } );
            window.Rebuild( );
            EditorTests.SelectSection( window, SettingsCatalogNames.Toolbar );
            Assert.False( Cell( window, CommandIds.ToolText, ToolbarLayout.Advanced ).IsChecked );
            Assert.True( Cell( window, CommandIds.ToolText, ToolbarLayout.Simple ).IsChecked );
            await Task.CompletedTask;
        } );
    }
}
