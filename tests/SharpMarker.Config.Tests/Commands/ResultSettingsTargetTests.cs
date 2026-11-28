using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class ResultSettingsTargetTests
{
    [Theory]
    [InlineData( "session.maxShapesPerPage" )]
    [InlineData( "overlay.contextMenu" )]
    [InlineData( "overlay.multiMonitor" )]
    [InlineData( "toolbar.enabled" )]
    [InlineData( "daemon.enabled" )]
    [InlineData( "daemon.updateCheckHours" )]
    public void ResultLinksRoundTripThroughAnExistingSettingsRow( string value )
    {
        var target = Assert.IsType<ConfiguratorFieldTarget>( ConfiguratorFieldTarget.Parse( value ) );
        Assert.Equal( value, target.ToString( ) );
        Assert.True( ConfiguratorSettings.HasRow( target.Section, target.Key ) );
    }
}
