using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class InputHudConfigTests
{
    [Theory]
    [InlineData( false, 0, 6 )]
    [InlineData( true, 1200, 24 )]
    [InlineData( true, 5000, 72 )]
    public void HudDisplayChoicesRoundTripThroughTheSettingsFile( bool modifiers, int fade, float size )
    {
        var config = new AppConfig { InputHud = new( ) { ShowBareModifiers = modifiers, FadeMs = fade, FontSize = size } };
        var json = ConfigurationStore.Format( config );
        using var document = JsonDocument.Parse( json );
        var hud = document.RootElement.GetProperty( "inputHud" );

        Assert.Equal( modifiers, hud.GetProperty( "showBareModifiers" ).GetBoolean( ) );
        Assert.Equal( fade, hud.GetProperty( "fadeMs" ).GetInt32( ) );
        Assert.Equal( size, hud.GetProperty( "fontSize" ).GetSingle( ) );
        var restored = JsonSerializer.Deserialize( json, ConfigJson.Default.AppConfig );
        Assert.NotNull( restored );
        Assert.Equal( config.InputHud, restored.Normalize( ).InputHud );
    }

    [Theory]
    [InlineData( float.NaN )]
    [InlineData( float.PositiveInfinity )]
    [InlineData( float.NegativeInfinity )]
    public void NonFiniteFontSizesKeepTheOriginalHudLook( float size )
    {
        Assert.Equal( 13, new InputHudConfig { FontSize = size }.Normalize( ).FontSize );
    }
}
