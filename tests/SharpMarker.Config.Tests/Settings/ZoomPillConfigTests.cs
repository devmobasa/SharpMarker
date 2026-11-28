using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class ZoomPillConfigTests
{
    [Fact]
    public void AuthoredChromeKeysRoundTripAndMissingKeysKeepTodaysLook( )
    {
        const string json = """
            {"overlay":{"zoomPillOnlyWhenZoomed":true,"zoomPillPosition":"TopLeft","zoomPillFontSize":24,"zoomPillPadding":12,
            "zoomPillBackground":"#12345680","zoomPillText":"#abcdef","zoomPillFontFamily":"Serif","statusBarFontFamily":"Monospace"}}
            """;
        var config = JsonSerializer
            .Deserialize( json, ConfigJson.Default.AppConfig )!
            .Normalize( );

        var serialized = JsonSerializer.Serialize( config, ConfigJson.Default.AppConfig );
        var loaded = JsonSerializer.Deserialize( serialized, ConfigJson.Default.AppConfig )!.Overlay;
        Assert.True( loaded.ZoomPillOnlyWhenZoomed );
        Assert.Equal( BadgePosition.TopLeft, loaded.ZoomPillPosition );
        Assert.Equal( (24, 12), (loaded.ZoomPillFontSize, loaded.ZoomPillPadding) );
        Assert.Equal( ("#12345680", "#abcdef"), (loaded.ZoomPillBackground, loaded.ZoomPillText) );
        Assert.Equal( ("Serif", "Monospace"), (loaded.ZoomPillFontFamily, loaded.StatusBarFontFamily) );

        var defaults = JsonSerializer.Deserialize( "{}", ConfigJson.Default.AppConfig )!.Overlay;
        Assert.False( defaults.ZoomPillOnlyWhenZoomed );
        Assert.Equal( BadgePosition.BottomRight, defaults.ZoomPillPosition );
        Assert.Equal( (13, 2), (defaults.ZoomPillFontSize, defaults.ZoomPillPadding) );
        Assert.Null( defaults.ZoomPillBackground );
        Assert.Null( defaults.ZoomPillText );
        Assert.Null( defaults.ZoomPillFontFamily );
        Assert.Null( defaults.StatusBarFontFamily );
    }

    [Theory]
    [InlineData( float.NaN, float.PositiveInfinity, 13, 2 )]
    [InlineData( -1, -1, 8, 0 )]
    [InlineData( 100, 100, 48, 32 )]
    [InlineData( 8, 32, 8, 32 )]
    public void InvalidValuesFallBackAndDimensionsAreBounded( float font, float padding, float expectedFont, float expectedPadding )
    {
        var normalized = new PresentationConfig
        {
            ZoomPillPosition = ( BadgePosition ) int.MaxValue,
            ZoomPillFontSize = font,
            ZoomPillPadding = padding,
            ZoomPillBackground = "invalid",
            ZoomPillText = " #AABBCC80 ",
            ZoomPillFontFamily = "bad\nfont",
            StatusBarFontFamily = " "
        }.Normalize( );
        Assert.Equal( BadgePosition.BottomRight, normalized.ZoomPillPosition );
        Assert.Equal( (expectedFont, expectedPadding), (normalized.ZoomPillFontSize, normalized.ZoomPillPadding) );
        Assert.Null( normalized.ZoomPillBackground );
        Assert.Equal( "#aabbcc80", normalized.ZoomPillText );
        Assert.Null( normalized.ZoomPillFontFamily );
        Assert.Null( normalized.StatusBarFontFamily );
    }

    [Fact]
    public void UnknownChromeFontsWarnWithoutDiscardingPortableAuthoredNames( )
    {
        var options = new PresentationConfig { ZoomPillFontFamily = " Unavailable Font ", StatusBarFontFamily = "Serif" }.Normalize( );
        var catalog = new FontCatalog( [] );
        var issue = Assert.Single( catalog.Validate( options ) );
        Assert.Equal( "overlay.zoomPillFontFamily", issue.Key );
        Assert.Equal( SettingsError.UnknownFont, issue.Error );
        Assert.Equal( "Unavailable Font", options.ZoomPillFontFamily );
    }
}
