using SharpMarker.App;
using SharpMarker.Services;

namespace SharpMarker.App.Tests;

public sealed class DaemonActionOptionsTests
{
    [Theory]
    [InlineData( "toggle_freeze", DaemonControl.ExecuteCommand, "toggle_freeze" )]
    [InlineData( "capture_full", DaemonControl.ExecuteCommand, "capture_full_screen" )]
    [InlineData( "capture_window", DaemonControl.ExecuteCommand, "capture_active_window" )]
    [InlineData( "capture_region", DaemonControl.ExecuteCommand, "capture_region" )]
    [InlineData( "toggle_help", DaemonControl.ExecuteCommand, "toggle_help" )]
    [InlineData( "toggle_board_picker", DaemonControl.ExecuteCommand, "toggle_scene_list" )]
    [InlineData( "toggle_light_mode", DaemonControl.TogglePassthrough, null )]
    [InlineData( "light_draw_toggle", DaemonControl.DrawToggle, null )]
    [InlineData( "light_draw_on", DaemonControl.DrawOn, null )]
    [InlineData( "light_draw_off", DaemonControl.DrawOff, null )]
    public void WayscriberNamesResolveToTheMatchingRequestInBothValueForms( string name, DaemonControl control, string? command )
    {
        var options = LaunchOptions.Parse( ["--daemon-action", name] );

        Assert.Equal( control, DaemonCommands.Resolve( options.RemoteCommand! )!.Control );
        Assert.Equal( command, DaemonCommands.Resolve( options.RemoteCommand! )!.CommandName );
        Assert.Equal( options, LaunchOptions.Parse( ["--daemon-action=" + name] ) );
    }

    [Theory]
    [InlineData( "--toggle" )]
    [InlineData( "--stop" )]
    [InlineData( "--signal" )]
    [InlineData( "--passthrough" )]
    [InlineData( "--draw-on" )]
    [InlineData( "--draw-off" )]
    [InlineData( "--draw-toggle" )]
    [InlineData( "--draw-stroke" )]
    [InlineData( "--light-toggle" )]
    [InlineData( "--light-draw-on" )]
    [InlineData( "--light-draw-off" )]
    [InlineData( "--light-draw-toggle" )]
    public void CommandRequestsConflictWithEveryOtherControlInEitherOrder( string control )
    {
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( [control, "--daemon-action=toggle_help"] ) );
        Assert.Throws<ArgumentException>( ( ) => LaunchOptions.Parse( ["--daemon-action=toggle_help", control] ) );
    }
}
