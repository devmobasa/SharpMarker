using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class ChangedSettingsTests
{
    [AvaloniaFact]
    public async Task ChangedToolbarSummariesDescribeTheCurrentVisibilityAndOrder( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Document.Update( config => config with
            {
                Toolbar = config.Toolbar.WithItemShownIn( ToolbarLayout.Simple, CommandIds.ToolPen, false ) with
                {
                    ItemOrder = [CommandIds.ToolHighlighter, CommandIds.ToolPen]
                }
            } );
            host.Window.Rebuild( );
            host.Click( "changed_settings" );
            var hidden = host.Find<Button>( "changed_toolbar_hiddenItems" ).GetVisualDescendants( ).OfType<TextBlock>( ).Select( block => block.Text );
            Assert.Contains( "1 hidden in Simple", hidden );
            Assert.Contains( "default none hidden", hidden );
            var order = host.Find<Button>( "changed_toolbar_itemOrder" ).GetVisualDescendants( ).OfType<TextBlock>( ).Select( block => block.Text ).ToArray( );
            Assert.Contains( "default built-in order", order );
            Assert.Contains( order, caption => caption is not null && caption.StartsWith( "Highlighter", StringComparison.Ordinal ) );
            await Task.CompletedTask;
        }, section: SettingsCatalogNames.Toolbar );
    }

    [AvaloniaFact]
    public async Task ReloadUpdatesCountsAndTheChangedRowResetReturnsToDefault( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var config = host.Document.Config;
            var changed = config with { Drawing = config.Drawing with { DefaultThickness = 12 } };
            Assert.True( new ConfigurationStore( host.Paths ).Save( changed ).Success );
            host.Click( EditorNames.Reload );
            await host.UntilIdleAsync( ( ) => host.Document.Config.Drawing.DefaultThickness == 12 );
            Assert.Equal( "Drawing: General, 1 changed", AutomationProperties.GetName( host.Find<ListBoxItem>( "section_drawing" ) ) );
            host.Click( "changed_settings" );
            var reset = host.Window.GetVisualDescendants( ).OfType<Button>( ).Single( button => button.Content is "↺" );
            AboutWindowTests.Click( reset );
            Assert.Equal( 6, host.Document.Config.Drawing.DefaultThickness );
            Assert.Contains( host.Window.GetVisualDescendants( ).OfType<TextBlock>( ), block => block.Text == "Everything is at its default" );
        }, section: SettingsCatalogNames.Drawing );
    }

    [AvaloniaFact]
    public async Task SidebarCountsFollowEditsResetAndDiscard( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var section = host.Find<ListBoxItem>( "section_drawing" );
            Assert.Equal( "Drawing: General, 0 changed", AutomationProperties.GetName( section ) );
            host.Find<NumericUpDown>( "drawing_defaultThickness" ).Value = 12;
            Assert.Equal( "Drawing: General, 1 changed", AutomationProperties.GetName( section ) );
            host.Click( "reset_drawing_defaultThickness" );
            SettingsWindowTests.EndFrame( );
            Assert.Equal( "Drawing: General, 0 changed", AutomationProperties.GetName( section ) );
            host.Find<NumericUpDown>( "drawing_defaultThickness" ).Value = 12;
            host.Click( EditorNames.Discard );
            await host.UntilIdleAsync( ( ) => !host.Document.Dirty );
            Assert.Equal( "Drawing: General, 0 changed", AutomationProperties.GetName( host.Find<ListBoxItem>( "section_drawing" ) ) );
        }, section: SettingsCatalogNames.Drawing );
    }

    [AvaloniaTheory]
    [InlineData( "changed" )]
    [InlineData( "modified" )]
    [InlineData( "已更改" )]
    [InlineData( "已修改" )]
    public async Task ChangedSearchShowsCurrentAndDefaultAndOpensTheRow( string query )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Find<NumericUpDown>( "drawing_defaultThickness" ).Value = 12;
            host.Type( EditorNames.SettingsSearch, query );
            await AboutWindowTests.Settle( );
            var open = host.Find<Button>( "changed_drawing_defaultThickness" );
            var captions = open.GetVisualDescendants( ).OfType<TextBlock>( ).Select( block => block.Text );
            Assert.Contains( "12 px", captions );
            Assert.Contains( "default 6 px", captions );
            AboutWindowTests.Click( open );
            await AboutWindowTests.Settle( );
            Assert.True( host.Find<NumericUpDown>( "drawing_defaultThickness" ).IsKeyboardFocusWithin );
        }, section: SettingsCatalogNames.Drawing );
    }

    [AvaloniaFact]
    public async Task RowMenuDiscoversResetAtDefaultAndCopiesTheKey( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var field = host.Find<NumericUpDown>( "drawing_defaultThickness" );
            var row = field.GetVisualAncestors( ).OfType<Border>( ).First( border => border.ContextMenu is not null );
            var menu = row.ContextMenu!;
            Assert.Equal( "Reset to default (6 px)", Assert.IsType<MenuItem>( menu.Items[0] ).Header );
            Assert.False( Assert.IsType<MenuItem>( menu.Items[0] ).IsEnabled );
            field.Value = 12;
            Assert.True( Assert.IsType<MenuItem>( menu.Items[0] ).IsEnabled );
            Assert.IsType<MenuItem>( menu.Items[1] ).RaiseEvent( new Avalonia.Interactivity.RoutedEventArgs( MenuItem.ClickEvent ) );
            await AboutWindowTests.Settle( );
            Assert.Equal( "drawing.defaultThickness", await host.Window.Clipboard!.TryGetTextAsync( ) );
            Assert.IsType<MenuItem>( menu.Items[0] ).RaiseEvent( new Avalonia.Interactivity.RoutedEventArgs( MenuItem.ClickEvent ) );
            Assert.Equal( 6, field.Value );
        }, section: SettingsCatalogNames.Drawing );
    }

    /// <summary>
    /// The Changed view selects no section, so any section opens from it with one click, the one shown before included. A rebuild in the
    /// Changed view, as Reset all, Discard and a language switch make, keeps it so: the sidebar does not select the earlier section again.
    /// </summary>
    [AvaloniaFact]
    public async Task ASectionOpensFromTheChangedViewAfterARebuild( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "changed_settings" ) );
            window.Rebuild( );

            Assert.Null( EditorTests.Sections( window ).SelectedItem );
            Assert.Equal( ConfiguratorText.English.Editor.Changed, PageTitle( window ) );

            EditorTests.SelectSection( window, SettingsCatalogNames.Capture );

            Assert.Equal( SettingsCatalog.Title( SettingsCatalogNames.Capture, ConfiguratorText.English ), PageTitle( window ) );
            await Task.CompletedTask;
        }, section: SettingsCatalogNames.Capture );
    }

    private static string? PageTitle( Window window ) => AboutWindowTests.Find<TextBlock>( window, EditorNames.PageTitle ).Text;
}
