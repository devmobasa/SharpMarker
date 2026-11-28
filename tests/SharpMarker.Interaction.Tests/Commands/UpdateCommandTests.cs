using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class UpdateCommandTests
{
    [Fact]
    public void CheckForUpdatesIsAPaletteCommandThatAsksTheAppAndKeepsTheOverlay( )
    {
        var catalog = new CommandCatalog( new AppConfig( ), UiText.English.Commands, UiText.English.Drag );
        var command = catalog.Get( CommandNames.CheckUpdates );
        var s = Scenario
            .Start( )
            .Command( CommandNames.CheckUpdates );

        Assert.Equal( "app.check-updates", command.Id.Value );
        Assert.Empty( command.Specification.DefaultBindings );
        Assert.Equal( CommandVisibility.Palette, command.Specification.Exposure );
        Assert.Contains( command, catalog.Search( "update" ) );
        Assert.Single( s.Effects.OfType<CheckForUpdates>( ) );
        Assert.Empty( s.Effects.OfType<Exit>( ) );
    }
}
