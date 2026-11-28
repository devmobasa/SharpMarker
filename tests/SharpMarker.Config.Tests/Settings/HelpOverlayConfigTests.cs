using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class HelpOverlayConfigTests
{
    [Fact]
    public void HelpStyleRoundTripsItsAuthoredKeysAndRetainsCurrentDefaults( )
    {
        const string json = """
            {"overlay":{"helpFontSize":19,"helpLineHeight":38,"helpPadding":12,"helpBackground":"#12345680",
            "helpBorderColor":"#abcdef","helpBorderWidth":3,"helpTextColor":"#ffeedd"}}
            """;
        var config = JsonSerializer.Deserialize( json, ConfigJson.Default.AppConfig )!.Normalize( );
        var saved = JsonSerializer.Serialize( config, ConfigJson.Default.AppConfig );
        var roundTrip = JsonSerializer.Deserialize( saved, ConfigJson.Default.AppConfig )!;
        Assert.Equal( config.Overlay, roundTrip.Overlay );
        Assert.Equal( (19, 38, 12, 3),
            (roundTrip.Overlay.HelpFontSize, roundTrip.Overlay.HelpLineHeight, roundTrip.Overlay.HelpPadding, roundTrip.Overlay.HelpBorderWidth) );
        Assert.Equal( ("#12345680", "#abcdef", "#ffeedd"),
            (roundTrip.Overlay.HelpBackground, roundTrip.Overlay.HelpBorderColor, roundTrip.Overlay.HelpTextColor) );

        var defaults = new PresentationConfig( );
        Assert.Equal( (13, 28, 0, 1), (defaults.HelpFontSize, defaults.HelpLineHeight, defaults.HelpPadding, defaults.HelpBorderWidth) );
        Assert.Null( defaults.HelpBackground );
        Assert.Null( defaults.HelpBorderColor );
        Assert.Null( defaults.HelpTextColor );
    }

    [Fact]
    public void NormalizationRejectsNonFiniteStylesAndBadColorsButPreservesFiniteReferenceValues( )
    {
        var config = new PresentationConfig
        {
            HelpFontSize = float.NaN,
            HelpLineHeight = float.PositiveInfinity,
            HelpPadding = float.NegativeInfinity,
            HelpBorderWidth = float.NaN,
            HelpBackground = "no color",
            HelpBorderColor = " #AABBCC80 ",
            HelpTextColor = "#zzzzzz"
        }.Normalize( );
        Assert.Equal( (13, 28, 0, 1), (config.HelpFontSize, config.HelpLineHeight, config.HelpPadding, config.HelpBorderWidth) );
        Assert.Null( config.HelpBackground );
        Assert.Equal( "#aabbcc80", config.HelpBorderColor );
        Assert.Null( config.HelpTextColor );

        var finite = (config with { HelpFontSize = 100, HelpLineHeight = -5, HelpPadding = -2, HelpBorderWidth = 0 }).Normalize( );
        Assert.Equal( (100, -5, -2, 0), (finite.HelpFontSize, finite.HelpLineHeight, finite.HelpPadding, finite.HelpBorderWidth) );
    }
}
