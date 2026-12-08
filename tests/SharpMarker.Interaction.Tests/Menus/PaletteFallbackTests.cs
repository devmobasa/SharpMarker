using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PaletteFallbackTests
{
    [Fact]
    public void ASearchWithoutMatchesCanContinueInSettings( )
    {
        var s = Open( "qzxqzxqzx" );

        s.Key( TestKeys.Enter );

        var launch = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( "qzxqzxqzx", launch.Search );
        Assert.Null( launch.Section );
    }

    [Fact]
    public void AnUnboundChordCanContinueInShortcutSearch( )
    {
        var s = Open( "Ctrl+Alt+Shift+F11" );

        s.Key( TestKeys.Down ).Key( TestKeys.Enter );

        var launch = Assert.Single( s.Effects.OfType<LaunchConfigurator>( ) );
        Assert.Equal( "Ctrl+Alt+Shift+F11", launch.Search );
        Assert.Equal( ConfiguratorSections.Keybindings, launch.Section );
    }

    [Fact]
    public void ShowAllCommandsClearsTheQueryWithoutClosingThePalette( )
    {
        var s = Open( "qzxqzxqzx" );

        s.Key( TestKeys.End ).Key( TestKeys.Enter );

        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKinds.SectionHeader, Label: "ALL COMMANDS" } );
        Assert.Empty( s.Effects.OfType<LaunchConfigurator>( ) );
    }

    private static Scenario Open( string query ) => Scenario.Start( ).Command( CommandNames.OpenCommandPalette ).Text( query );
}
