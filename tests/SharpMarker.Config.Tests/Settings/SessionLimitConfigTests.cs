using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class SessionLimitConfigTests
{
    [Fact]
    public void TheDefaultsKeepTenThousandShapesPerPageAndFollowTheRuntimeUndoLimit( )
    {
        var config = new AppConfig( );
        Assert.Equal( 10000, config.Session.MaxShapesPerPage );
        Assert.Null( config.Session.MaxPersistedUndoDepth );
        var json = JsonNode.Parse( ConfigurationStore.Format( config ) )!;
        Assert.Equal( 10000, json["session"]!["maxShapesPerPage"]!.GetValue<int>( ) );
        Assert.Null( json["session"]!["maxPersistedUndoDepth"] );
    }

    [Theory]
    [InlineData( -1, 1, 10 )]
    [InlineData( 0, 1, 10 )]
    [InlineData( 20, 20, 20 )]
    [InlineData( int.MaxValue, int.MaxValue, 1000 )]
    public void ShapeAndPersistedUndoLimitsNormalizeToTheirPublishedRanges( int input, int shapes, int depth )
    {
        var config = new SessionConfig { MaxShapesPerPage = input, MaxPersistedUndoDepth = input }.Normalize( );
        Assert.Equal( shapes, config.MaxShapesPerPage );
        Assert.Equal( depth, config.MaxPersistedUndoDepth );
        Assert.Null( (config with { MaxPersistedUndoDepth = null }).Normalize( ).MaxPersistedUndoDepth );
    }
}
