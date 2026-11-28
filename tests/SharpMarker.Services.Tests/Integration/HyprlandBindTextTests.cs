using SharpMarker.Config;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Tests;

public sealed class HyprlandBindTextTests
{
    [Theory]
    [InlineData( true, "hl.bind(\"SUPER + CTRL + SHIFT + F\", hl.dsp.exec_cmd(\"/opt/sm/wayscriber --daemon-action enter_pen_mode\"))" )]
    [InlineData( false, "bind = SUPER CTRL SHIFT, F, exec, /opt/sm/wayscriber --daemon-action enter_pen_mode" )]
    public void SuggestedGlobalBindUsesOnlyTheFirstChordAndAddsSuper( bool lua, string expected )
    {
        var command = CommandSpecifications.All.Single( item => item.Id.Value == CommandIds.ToolPen );
        var actual = HyprlandBindText.ForCommand( command, ["Ctrl+Shift+F", "Alt+K"], lua, "/opt/sm/wayscriber" );
        Assert.Equal( expected, actual );
    }

    [Fact]
    public void CommandsNeedingValuesCannotProduceARunnableBind( )
    {
        var command = CommandSpecifications.All.First( item => item.RequiresValue );
        Assert.Throws<ArgumentException>( ( ) => HyprlandBindText.ForCommand( command, ["F"], true, "wayscriber" ) );
    }

    [Fact]
    public void ClassicBindRejectsAMultilineLauncher( )
    {
        var command = CommandSpecifications.All.Single( item => item.Id.Value == CommandIds.ToolPen );
        Assert.Throws<ArgumentException>( ( ) => HyprlandBindText.ForCommand( command, ["F"], false, "/tmp/line\nbreak/wayscriber" ) );
    }
}
