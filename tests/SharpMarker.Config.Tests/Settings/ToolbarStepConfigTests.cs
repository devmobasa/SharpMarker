using System.Text.Json;

namespace SharpMarker.Config.Tests;

public sealed class ToolbarStepConfigTests
{
    [Fact]
    public void MissingStepSettingsDefaultOffAndNormalizationRetainsExplicitValues( )
    {
        var missing = JsonSerializer.Deserialize( "{\"toolbar\":{}}", ConfigJson.Default.AppConfig )!.Normalize( );
        Assert.False( missing.Toolbar.StepSection );
        Assert.False( missing.Toolbar.StepDelay );

        var enabled = new AppConfig { Toolbar = new( ) { StepSection = true, StepDelay = true } }.Normalize( );
        var json = JsonSerializer.Serialize( enabled, ConfigJson.Default.AppConfig );
        Assert.Contains( "\"stepSection\": true", json, StringComparison.Ordinal );
        Assert.Contains( "\"stepDelay\": true", json, StringComparison.Ordinal );

        var reloaded = JsonSerializer.Deserialize( json, ConfigJson.Default.AppConfig )!.Normalize( );
        Assert.True( reloaded.Toolbar.StepSection );
        Assert.True( reloaded.Toolbar.StepDelay );
    }

    [Theory]
    [InlineData( "{\"toolbar\":{\"stepSection\":true}}", true, false )]
    [InlineData( "{\"toolbar\":{\"stepDelay\":true}}", false, true )]
    public void EachAuthoredSwitchKeepsItsOwnWireName( string json, bool buttons, bool delay )
    {
        var config = JsonSerializer.Deserialize( json, ConfigJson.Default.AppConfig )!.Normalize( );
        var serialized = JsonSerializer.Serialize( config, ConfigJson.Default.AppConfig );
        var reloaded = JsonSerializer.Deserialize( serialized, ConfigJson.Default.AppConfig )!;

        Assert.Equal( buttons, reloaded.Toolbar.StepSection );
        Assert.Equal( delay, reloaded.Toolbar.StepDelay );
    }
}
