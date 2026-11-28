using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class ToolbarScaleConfigTests
{
    [Theory]
    [InlineData( 0.5f, 0.5f )]
    [InlineData( 1, 1 )]
    [InlineData( 1.5f, 1.5f )]
    [InlineData( 2, 2 )]
    [InlineData( 3, 3 )]
    [InlineData( 0, 0.5f )]
    [InlineData( 10, 3 )]
    public void ScaleIsNormalizedAndRoundTripsWithItsPublicKey( float value, float expected )
    {
        var config = new AppConfig { Toolbar = new( ) { Scale = value } }.Normalize( );
        var json = ConfigurationStore.Format( config );
        using var document = JsonDocument.Parse( json );
        Assert.Equal( expected, document.RootElement.GetProperty( "toolbar" ).GetProperty( "scale" ).GetSingle( ) );
        var restored = JsonSerializer.Deserialize( json, ConfigJson.Default.AppConfig );
        Assert.NotNull( restored );
        Assert.Equal( expected, restored.Normalize( ).Toolbar.Scale );
    }

    [Theory]
    [InlineData( float.NaN )]
    [InlineData( float.PositiveInfinity )]
    [InlineData( float.NegativeInfinity )]
    public void MissingAndNonFiniteScaleKeepTheExistingSize( float scale )
    {
        Assert.Equal( 1, new ToolbarConfig { Scale = scale }.Normalize( ).Scale );
        var restored = JsonSerializer.Deserialize( "{}", ConfigJson.Default.ToolbarConfig );
        Assert.NotNull( restored );
        Assert.Equal( 1, restored.Scale );
    }
}
