using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class DebugInfoCommandTests
{
    [Fact]
    public void CopyDebugInfoIsAnAppPaletteCommandWithoutAKeyThatAsksTheAppAndKeepsTheOverlay( )
    {
        var catalog = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag );
        var command = catalog.Get( CommandNames.CopyDebugInfo );
        var s = Scenario
            .Start( )
            .Command( CommandNames.CopyDebugInfo );

        Assert.Equal( ("app.copy-debug-info", "copy_debug_info", "Copy debug info"), (command.Id.Value, command.Name, command.Label) );
        Assert.Equal( "App", command.Category );
        Assert.Empty( command.Specification.DefaultBindings );
        Assert.Equal( CommandVisibility.Palette, command.Specification.Exposure );
        Assert.Contains( command, catalog.Search( "doctor" ) );
        Assert.Contains( command, catalog.Search( "bug report" ) );
        Assert.Single( s.Effects.OfType<CopyDebugInfo>( ) );
        Assert.Empty( s.Effects.OfType<Exit>( ) );
    }

    [Fact]
    public void TheChineseCatalogueNamesItAndFindsItByItsChineseWords( )
    {
        var catalog = new CommandCatalog( new AppConfig( ), UiText.SimplifiedChinese.Commands, UiText.SimplifiedChinese.Drag );
        var command = catalog.Get( CommandNames.CopyDebugInfo );

        Assert.Equal( "复制调试信息", command.Label );
        Assert.Contains( command, catalog.Search( "诊断" ) );
    }
}
