using System.Text.Json;
using Wayscriber.Config;

namespace Wayscriber.Config.Tests;

public sealed class FrozenBadgeConfigTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void FrozenChipSeedRoundTripsAndDefaultsToShown( bool shown )
    {
        var config = new AppConfig { Overlay = new( ) { ShowFrozenBadge = shown } }.Normalize( );
        var json = ConfigurationStore.Format( config );
        using var document = JsonDocument.Parse( json );
        Assert.Equal( shown, document.RootElement.GetProperty( "overlay" ).GetProperty( "showFrozenBadge" ).GetBoolean( ) );
        Assert.Equal( shown, JsonSerializer.Deserialize( json, ConfigJson.Default.AppConfig )!.Overlay.ShowFrozenBadge );
        Assert.True( JsonSerializer.Deserialize( "{}", ConfigJson.Default.AppConfig )!.Overlay.ShowFrozenBadge );
    }
}
