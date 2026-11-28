using System.Runtime.Versioning;
using SharpMarker.Config;
using SharpMarker.Services.Images;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[SupportedOSPlatform( "linux" )]
public sealed class ConfiguratorDeepLinkTests
{
    [Theory]
    [InlineData( ConfiguratorSections.Keybindings )]
    [InlineData( ConfiguratorSections.Boards )]
    [InlineData( ConfiguratorSections.Presets )]
    [InlineData( ConfiguratorSections.Overlay )]
    public async Task TheBundledCompanionReceivesTheConfigPathAndSectionAsSeparateArguments( string section )
    {
        using var companion = new StandInTool( "printf '%s\\n' \"$@\" > \"$0.args\"\nprintf '{\"event\":\"ready\"}\\n'\n",
            "SharpMarker.Configurator" );
        var command = CompanionBundle.Command( companion.Folder, ConfiguratorLaunchArguments.For( "settings with spaces.json", section ) );
        Assert.NotNull( command );

        var result = await new ConfiguratorRunner( ).RunAsync( command, TestContext.Current.CancellationToken );

        Assert.Null( result.Failure );
        Assert.Equal( ["--owner-pipe", "--config", "settings with spaces.json", "--section", section], File.ReadAllLines( companion.Path + ".args" ) );
    }

    [Fact]
    public void TheSearchTextFollowsTheSectionAsItsOwnArgumentPair( )
    {
        Assert.Equal( ["--owner-pipe", "--config", "a.json", "--search", "pen width"], ConfiguratorLaunchArguments.For( "a.json", null, "pen width" ) );
        Assert.Equal( ["--owner-pipe", "--config", "a.json", "--section", "boards", "--search", "x"],
            ConfiguratorLaunchArguments.For( "a.json", "boards", "x" ) );
    }

    [Theory]
    [InlineData( "session.maxShapesPerPage" )]
    [InlineData( "session.maxFileSizeMb" )]
    [InlineData( "drawing.defaultThickness" )]
    [InlineData( "overlay.contextMenu" )]
    [InlineData( "overlay.multiMonitor" )]
    [InlineData( "toolbar.enabled" )]
    [InlineData( "daemon.enabled" )]
    [InlineData( "daemon.updateCheckHours" )]
    public void DecisionFieldsRoundTripThroughTheCompanionArguments( string value )
    {
        var target = ConfiguratorFieldTarget.Parse( value );
        Assert.NotNull( target );
        Assert.Equal( value, target.ToString( ) );
        Assert.Equal( ["--owner-pipe", "--config", "a.json", "--section", target.Section, "--field", value],
            ConfiguratorLaunchArguments.For( "a.json", target.Section, field: target ) );
    }
}
