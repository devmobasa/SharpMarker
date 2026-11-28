using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchLongPressTextTests
{
    [Theory]
    [InlineData( TouchHelpKey.LongPress, "Long-press", "长按" )]
    [InlineData( TouchHelpKey.OpenMenu, "Open the menu", "打开菜单" )]
    public void HoldCaptionsAreBilingualAndTransformExactlyOnce( TouchHelpKey key, string english, string chinese )
    {
        Assert.Equal( english, UiText.English.CommandPanel.Touch[key] );
        Assert.Equal( chinese, UiText.SimplifiedChinese.CommandPanel.Touch[key] );
        Assert.Equal( PseudoLocale.Expand( english ), PseudoLocale.Text.CommandPanel.Touch[key] );
    }
}
