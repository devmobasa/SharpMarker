using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class SmallCommandConfigTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-small-commands-" ).FullName;

    [Theory]
    [InlineData( "board_switch_recent", "boards.switch-recent", "Recent board", "" )]
    [InlineData( "open_capture_folder", "app.open-capture-folder", "Open capture folder", "Ctrl+Alt+O" )]
    [InlineData( "open_configurator_keybindings", "app.open-configurator-keybindings", "Edit shortcuts…", "" )]
    [InlineData( "open_configurator_boards", "app.open-configurator-boards", "Edit board defaults…", "" )]
    [InlineData( "open_configurator_presets", "app.open-configurator-presets", "Edit presets & colours…", "" )]
    [InlineData( "open_configurator_onboarding_hints", "app.open-configurator-onboarding-hints", "Tip settings…", "" )]
    [InlineData( "clear_saved_tool_state", "tool.reset-defaults", "Reset tool defaults", "" )]
    [InlineData( "hold_eraser", "tool.hold-eraser", "Erase while held", "StylusSecondary" )]
    [InlineData( "toggle_radial_menu", "tool.radial-menu", "Radial menu", "StylusPrimary" )]
    public void ActionNamesLoadAsBindableCommandsAndRoundTrip( string action, string id, string label, string defaults )
    {
        var store = new ConfigurationStore( new AppPaths( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root,
            Path.Combine( _root, "data" ) ) );
        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, "{\"keybindings\":{\"" + action + "\":[\"Ctrl+Alt+J\"]}}" );

        var loaded = store.Load( );
        Assert.Empty( loaded.Issues );
        Assert.Equal( ["Ctrl+Alt+J"], loaded.Config.Keybindings[new( id )] );
        var command = Assert.Single( CommandSpecifications.All, command => command.Name == action );
        Assert.Equal( label, command.Label );
        Assert.Equal( defaults, string.Join( " / ", command.DefaultBindings ) );
        Assert.True( command.Bindable );
        Assert.True( command.Exposure.HasFlag( CommandVisibility.Palette | CommandVisibility.Help ) );

        Assert.True( store.SaveSnapshot( loaded ).Success );
        Assert.Equal( ["Ctrl+Alt+J"], store.Load( ).Config.Keybindings[new( id )] );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
