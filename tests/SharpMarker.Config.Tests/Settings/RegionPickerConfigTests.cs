using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

/// <summary>Wayscriber's region picker switches, show_size_readout, show_legend and show_loupe, as capture settings with its defaults.</summary>
public sealed class RegionPickerConfigTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sharp-next-region-picker-" ).FullName;

    [Theory]
    [InlineData( "{}", true, true, false, 0 )]
    [InlineData( "{\"showRegionSizeReadout\":false,\"showRegionLegend\":false,\"showRegionLoupe\":true}", false, false, true, 0 )]
    [InlineData( "{\"showRegionSizeReadout\":\"no\",\"showRegionLegend\":0,\"showRegionLoupe\":null}", true, true, false, 3 )]
    public void PickerSwitchesAreTypedRecoverIndependentlyAndRoundTrip( string section, bool readout, bool legend, bool loupe, int issues )
    {
        var store = new ConfigurationStore( new AppPaths( Path.Combine( _root, "state" ), Path.Combine( _root, "config" ), _root,
            Path.Combine( _root, "data" ) ) );

        Directory.CreateDirectory( Path.GetDirectoryName( store.WritePath )! );
        File.WriteAllText( store.WritePath, "{\"capture\":" + section + "}" );
        var loaded = store.Load( );
        Assert.Equal( issues, loaded.Issues.Length );
        Assert.Equal( (readout, legend, loupe), Switches( loaded.Config.Capture ) );
        Assert.True( store.SaveSnapshot( loaded )
            .Success );

        var reloaded = store.Load( );
        Assert.Empty( reloaded.Issues );
        Assert.Equal( (readout, legend, loupe), Switches( reloaded.Config.Capture ) );
    }

    [Fact]
    public void TheSwitchesAreWrittenUnderCaptureWithWayscribersDefaults( )
    {
        var json = ConfigurationStore.Format( new AppConfig( ).Normalize( ) );
        using var document = JsonDocument.Parse( json );
        var capture = document.RootElement.GetProperty( "capture" );

        Assert.True( capture
            .GetProperty( "showRegionSizeReadout" )
            .GetBoolean( ) );

        Assert.True( capture
            .GetProperty( "showRegionLegend" )
            .GetBoolean( ) );

        Assert.False( capture
            .GetProperty( "showRegionLoupe" )
            .GetBoolean( ) );
    }

    private static (bool Readout, bool Legend, bool Loupe) Switches( CaptureConfig capture ) =>
        (capture.ShowRegionSizeReadout, capture.ShowRegionLegend, capture.ShowRegionLoupe);

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
