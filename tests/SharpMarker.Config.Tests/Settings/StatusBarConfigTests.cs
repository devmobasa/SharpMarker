using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class StatusBarConfigTests
{
    [Fact]
    public void AuthoredStatusOptionsRoundTripWithStableKeysAndDefaults( )
    {
        const string json = """
            {"overlay":{"showActiveOutput":false,"showStatusSelectionInfo":false,"showStatusBoard":false,"showStatusPage":false,
            "showStatusColor":false,"showStatusTool":false,"showStatusSize":false,"showStatusContextIndicators":false,
            "showStatusToolbarHint":false,"showStatusHelp":false,"showStatusAbout":true,"statusBarInteractive":false,
            "statusBarPosition":"TopRight","statusBarFontSize":19,"statusBarPadding":12,"statusBarDotRadius":7,
            "statusBarBackground":"#11223380","statusBarText":"#ffeecc"}}
            """;
        var config = JsonSerializer.Deserialize( json, ConfigJson.Default.AppConfig )!;
        var roundTrip = JsonSerializer.Deserialize( JsonSerializer.Serialize( config, ConfigJson.Default.AppConfig ), ConfigJson.Default.AppConfig )!;
        Assert.All( StatusBarNames.Items, item => Assert.Equal( item.Item == StatusBarItem.About, item.Read( roundTrip.Overlay ) ) );
        Assert.False( roundTrip.Overlay.StatusBarInteractive );
        Assert.Equal( BadgePosition.TopRight, roundTrip.Overlay.StatusBarPosition );
        Assert.Equal( (19, 12, 7), (roundTrip.Overlay.StatusBarFontSize, roundTrip.Overlay.StatusBarPadding, roundTrip.Overlay.StatusBarDotRadius) );
        Assert.Equal( ("#11223380", "#ffeecc"), (roundTrip.Overlay.StatusBarBackground, roundTrip.Overlay.StatusBarText) );

        var defaults = new PresentationConfig( );
        Assert.All( StatusBarNames.Items, item => Assert.Equal( item.Item != StatusBarItem.About, item.Read( defaults ) ) );
        Assert.Equal( (13, 8, 5), (defaults.StatusBarFontSize, defaults.StatusBarPadding, defaults.StatusBarDotRadius) );
        Assert.Equal( BadgePosition.BottomLeft, defaults.StatusBarPosition );
        Assert.True( defaults.StatusBarInteractive );
        Assert.Null( defaults.StatusBarBackground );
        Assert.Null( defaults.StatusBarText );
    }

    [Fact]
    public void NormalizationRejectsInvalidEnumsColorsAndNonFiniteStylesButPreservesFiniteReferenceValues( )
    {
        var normalized = new PresentationConfig
        {
            StatusBarPosition = ( BadgePosition ) int.MaxValue,
            StatusBarFontSize = float.NaN,
            StatusBarPadding = float.PositiveInfinity,
            StatusBarDotRadius = float.NegativeInfinity,
            StatusBarBackground = "not a color",
            StatusBarText = " #AABBCC80 "
        }.Normalize( );

        Assert.Equal( BadgePosition.BottomLeft, normalized.StatusBarPosition );
        Assert.Equal( (13, 8, 5), (normalized.StatusBarFontSize, normalized.StatusBarPadding, normalized.StatusBarDotRadius) );
        Assert.Null( normalized.StatusBarBackground );
        Assert.Equal( "#aabbcc80", normalized.StatusBarText );

        var finite = (normalized with { StatusBarFontSize = 100, StatusBarPadding = -2, StatusBarDotRadius = 0 }).Normalize( );
        Assert.Equal( (100, -2, 0), (finite.StatusBarFontSize, finite.StatusBarPadding, finite.StatusBarDotRadius) );
    }
}
