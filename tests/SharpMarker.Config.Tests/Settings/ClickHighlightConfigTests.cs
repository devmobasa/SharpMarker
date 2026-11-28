using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class ClickHighlightConfigTests
{
    [Fact]
    public void MissingSettingsPreserveTheOriginalRingsAndAuthoredChoicesRoundTrip( )
    {
        var defaults = JsonSerializer
            .Deserialize( "{}", ConfigJson.Default.AppConfig )!
            .Normalize( ).ClickHighlight;

        Assert.False( defaults.Enabled );
        Assert.Equal( 48, defaults.Radius );
        Assert.Equal( 4, defaults.OutlineThickness );
        Assert.Equal( 500, defaults.DurationMs );
        Assert.Equal( "#00000000", defaults.FillColor );
        Assert.Equal( "#ffc107ff", defaults.OutlineColor );
        Assert.False( defaults.UsePenColor );

        const string json = """
            {"clickHighlight":{"enabled":true,"radius":80,"outlineThickness":8,"durationMs":1200,
            "fillColor":"#12345678","outlineColor":"#abcdef","usePenColor":true}}
            """;

        var loaded = JsonSerializer
            .Deserialize( json, ConfigJson.Default.AppConfig )!
            .Normalize( );

        var written = ConfigurationStore.Format( loaded );
        using var document = JsonDocument.Parse( written );
        var ring = document.RootElement.GetProperty( "clickHighlight" );
        Assert.True( ring.GetProperty( "enabled" ).GetBoolean( ) );
        Assert.Equal( 80, ring.GetProperty( "radius" ).GetSingle( ) );
        Assert.Equal( 8, ring.GetProperty( "outlineThickness" ).GetSingle( ) );
        Assert.Equal( 1200, ring.GetProperty( "durationMs" ).GetInt32( ) );
        Assert.Equal( "#12345678", ring.GetProperty( "fillColor" ).GetString( ) );
        Assert.Equal( "#abcdef", ring.GetProperty( "outlineColor" ).GetString( ) );
        Assert.True( ring.GetProperty( "usePenColor" ).GetBoolean( ) );
        Assert.Equal( loaded.ClickHighlight, JsonSerializer.Deserialize( written, ConfigJson.Default.AppConfig )!.ClickHighlight );
    }

    [Theory]
    [InlineData( -1, -1, -1, 16, 1, 150 )]
    [InlineData( 80, 8, 1200, 80, 8, 1200 )]
    [InlineData( 999, 99, 9999, 160, 12, 1500 )]
    [InlineData( float.NaN, float.NaN, 500, 48, 4, 500 )]
    [InlineData( float.PositiveInfinity, float.NegativeInfinity, 500, 48, 4, 500 )]
    public void SizesAndLifetimeUseTheReferenceRanges(
        float radius, float outline, int duration, float expectedRadius, float expectedOutline, int expectedDuration )
    {
        var ring = new ClickHighlightConfig { Radius = radius, OutlineThickness = outline, DurationMs = duration }.Normalize( );

        Assert.Equal( expectedRadius, ring.Radius );
        Assert.Equal( expectedOutline, ring.OutlineThickness );
        Assert.Equal( expectedDuration, ring.DurationMs );
    }

    [Theory]
    [InlineData( " #AABBCC80 ", "#aabbcc80", "#aabbcc80" )]
    [InlineData( "#AABBCC", "#aabbcc", "#aabbcc" )]
    [InlineData( "#gg0000", "#00000000", "#ffc107ff" )]
    [InlineData( "#abc", "#abc", "#abc" )]
    [InlineData( "#abcd", "#00000000", "#ffc107ff" )]
    [InlineData( "", "#00000000", "#ffc107ff" )]
    public void ColorsUseHexRgbaOrTheirIndividualDefaults( string input, string fill, string outline )
    {
        var ring = new ClickHighlightConfig { FillColor = input, OutlineColor = input }.Normalize( );

        Assert.Equal( fill, ring.FillColor );
        Assert.Equal( outline, ring.OutlineColor );
    }
}
