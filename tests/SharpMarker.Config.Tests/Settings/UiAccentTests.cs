using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class UiAccentTests
{
    [Theory]
    [InlineData( "default", true )]
    [InlineData( "desktop", true )]
    [InlineData( "#123aBC", true )]
    [InlineData( "#123", true )]
    [InlineData( "#1234", false )]
    [InlineData( "#12345680", false )]
    [InlineData( "#zz0000", false )]
    [InlineData( "", false )]
    public void AccentAcceptsOnlyNamedChoicesOrOpaqueHexColours( string value, bool valid )
    {
        Assert.Equal( valid, UiAccentNames.IsValid( value ) );
        Assert.Equal( valid ? value : "default", new UiConfig { Accent = value }.Normalize( ).Accent );
    }

    [Fact]
    public void RuntimePortalAnswersNeverBecomeStoredConfiguration( )
    {
        var config = new AppConfig { Ui = new( ) { Accent = "desktop", DesktopLight = true, DesktopAccent = "#0088CC", DesktopReducedMotion = true } };
        var json = JsonSerializer.Serialize( config, ConfigJson.Default.AppConfig );
        using var document = JsonDocument.Parse( json );
        var ui = document.RootElement.GetProperty( "ui" );
        Assert.Equal( "desktop", ui.GetProperty( "accent" ).GetString( ) );
        Assert.False( ui.TryGetProperty( "desktopLight", out _ ) );
        Assert.False( ui.TryGetProperty( "desktopAccent", out _ ) );
        Assert.False( ui.TryGetProperty( "desktopReducedMotion", out _ ) );
    }
}
