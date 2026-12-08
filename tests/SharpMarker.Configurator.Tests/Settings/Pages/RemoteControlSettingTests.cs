using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator.Tests;

public sealed class RemoteControlSettingTests
{
    [Fact]
    public void TheRemoteControlSwitchHasCaptionsInBothLanguages( )
    {
        var english = SettingsCatalog.Setting( "daemon", "allowRemoteControl", ConfiguratorText.English );
        var language = ConfiguratorLanguages.Shipped.Resolve( SharpMarker.Config.UiLanguageNames.SimplifiedChinese, new( ) );
        var chinese = SettingsCatalog.Setting( "daemon", "allowRemoteControl", language );

        Assert.Equal( "Allow scripts and agents to control Wayscriber", english.Label );
        Assert.Equal( "允许脚本和代理控制 Wayscriber", chinese.Label );
    }
}
