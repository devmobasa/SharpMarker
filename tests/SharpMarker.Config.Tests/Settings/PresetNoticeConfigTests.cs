using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class PresetNoticeConfigTests
{
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void PresetNoticeSeedRoundTripsWithItsPublicKey( bool enabled )
    {
        var config = new AppConfig { Toolbar = new( ) { ShowPresetToasts = enabled } }.Normalize( );
        var json = ConfigurationStore.Format( config );
        using var document = JsonDocument.Parse( json );
        Assert.Equal( enabled, document.RootElement.GetProperty( "toolbar" ).GetProperty( "showPresetToasts" ).GetBoolean( ) );
        var restored = JsonSerializer.Deserialize( json, ConfigJson.Default.AppConfig )!;
        Assert.Equal( enabled, restored.Toolbar.ShowPresetToasts );
        Assert.True( new ToolbarConfig( ).ShowPresetToasts );
    }
}
