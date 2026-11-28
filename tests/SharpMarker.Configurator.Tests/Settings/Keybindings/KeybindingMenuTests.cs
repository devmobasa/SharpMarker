using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class KeybindingMenuTests
{
    [AvaloniaFact]
    public void CommandsNeedingValuesExplainWhyTheirCopyActionsAreDisabled( )
    {
        var command = CommandSpecifications.All.First( item => item.RequiresValue );
        var row = new KeybindingRow( command, ConfiguratorText.English );
        var menu = row.Container.ContextMenu!;
        Assert.Equal( 2, menu.Items.Count );
        foreach ( var action in menu.Items.OfType<MenuItem>( ) )
        {
            Assert.False( action.IsEnabled );
            Assert.Equal( "Compositor binds can't run commands that need a value", ToolTip.GetTip( action ) );
        }
    }

    [AvaloniaFact]
    public async Task MoreMenuReportsChangesAndCopiesThePathAndChangedJson( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var button = host.Find<Button>( "keybindings_more" );
            var menu = Assert.IsType<MenuFlyout>( button.Flyout );
            menu.ShowAt( button );
            Assert.Equal( "No changes from defaults", Assert.IsType<MenuItem>( menu.Items[0] ).Header );
            Assert.False( Assert.IsType<MenuItem>( menu.Items[2] ).IsEnabled );
            Assert.IsType<MenuItem>( menu.Items[1] ).RaiseEvent( new RoutedEventArgs( MenuItem.ClickEvent ) );
            Assert.Equal( host.Document.WritePath, await host.Window.Clipboard!.TryGetTextAsync( ) );
            menu.Hide( );
            host.Document.Update( config => config with { Keybindings = config.Keybindings.SetItem( new( CommandIds.ToolPen ), ["Ctrl+K"] ) } );
            host.Window.Rebuild( );
            button = host.Find<Button>( "keybindings_more" );
            menu = Assert.IsType<MenuFlyout>( button.Flyout );
            menu.ShowAt( button );
            Assert.Equal( "1 shortcut changed from defaults", Assert.IsType<MenuItem>( menu.Items[0] ).Header );
            Assert.True( Assert.IsType<MenuItem>( menu.Items[2] ).IsEnabled );
            Assert.IsType<MenuItem>( menu.Items[2] ).RaiseEvent( new RoutedEventArgs( MenuItem.ClickEvent ) );
            var json = System.Text.Json.Nodes.JsonNode.Parse( (await host.Window.Clipboard!.TryGetTextAsync( ))! );
            Assert.Equal( "Ctrl+K", json!["tool.pen"]![0]!.GetValue<string>( ) );
            Assert.Single( json.AsObject( ) );
            menu.Hide( );
        }, section: ConfiguratorSections.Keybindings );
    }

    [AvaloniaTheory]
    [InlineData( 0, "wayscriber", "hl.bind(\"SUPER + F\", hl.dsp.exec_cmd(\"wayscriber --daemon-action enter_pen_mode\"))" )]
    [InlineData( 1, "wayscriber", "bind = SUPER, F, exec, wayscriber --daemon-action enter_pen_mode" )]
    [InlineData( 0, "/fixture/.local/bin/wayscriber",
        "hl.bind(\"SUPER + F\", hl.dsp.exec_cmd(\"/fixture/.local/bin/wayscriber --daemon-action enter_pen_mode\"))" )]
    [InlineData( 1, "/fixture/.local/bin/wayscriber", "bind = SUPER, F, exec, /fixture/.local/bin/wayscriber --daemon-action enter_pen_mode" )]
    [InlineData( 0, "/fixture/home with space/.local/bin/wayscriber",
        "hl.bind(\"SUPER + F\", hl.dsp.exec_cmd(\"'/fixture/home with space/.local/bin/wayscriber' --daemon-action enter_pen_mode\"))" )]
    [InlineData( 1, "/fixture/home with space/.local/bin/wayscriber",
        "bind = SUPER, F, exec, '/fixture/home with space/.local/bin/wayscriber' --daemon-action enter_pen_mode" )]
    [InlineData( 0, "/fixture/owner's/.local/bin/wayscriber",
        "hl.bind(\"SUPER + F\", hl.dsp.exec_cmd(\"'/fixture/owner'\\\\''s/.local/bin/wayscriber' --daemon-action enter_pen_mode\"))" )]
    [InlineData( 1, "/fixture/owner's/.local/bin/wayscriber",
        "bind = SUPER, F, exec, '/fixture/owner'\\''s/.local/bin/wayscriber' --daemon-action enter_pen_mode" )]
    [InlineData( 0, "/fixture/用户/.local/bin/wayscriber",
        "hl.bind(\"SUPER + F\", hl.dsp.exec_cmd(\"'/fixture/用户/.local/bin/wayscriber' --daemon-action enter_pen_mode\"))" )]
    [InlineData( 1, "/fixture/用户/.local/bin/wayscriber", "bind = SUPER, F, exec, '/fixture/用户/.local/bin/wayscriber' --daemon-action enter_pen_mode" )]
    public async Task CommandMenuCopiesACompositorBinding( int item, string launcher, string expected )
    {
        await PresetsTestHost.Run( async host =>
        {
            var row = host.Find<Border>( KeybindingNames.Of( KeybindingNames.Row, new CommandId( CommandIds.ToolPen ) ) );
            var menu = row.ContextMenu!;
            Assert.NotNull( menu );
            Assert.IsType<MenuItem>( menu.Items[item] ).RaiseEvent( new RoutedEventArgs( MenuItem.ClickEvent ) );
            await AboutWindowTests.Settle( );
            Assert.Equal( expected, await host.Window.Clipboard!.TryGetTextAsync( ) );
        }, section: ConfiguratorSections.Keybindings, launcher: ( ) => launcher );
    }
}
