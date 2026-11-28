using System.Text.Json.Nodes;
using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class LaserConfigTests
{
    [Fact]
    public void OutOfRangeLaserSettingsClampAndAnUnreadableColourFallsBack( )
    {
        var overlay = new PresentationConfig { LaserColor = "crimson", LaserWidth = 100, LaserHoldMs = -5, LaserFadeMs = 90_000 }.Normalize( );

        Assert.Equal( LaserValues.DefaultColor, overlay.LaserColor );
        Assert.Equal( LaserValues.MaximumWidth, overlay.LaserWidth );
        Assert.Equal( 0, overlay.LaserHoldMs );
        Assert.Equal( LaserValues.MaximumFadeMs, overlay.LaserFadeMs );
        Assert.Equal( "#00ff0080", new PresentationConfig { LaserColor = " #00FF0080 " }.Normalize( ).LaserColor );
        Assert.Equal( LaserValues.DefaultWidth, new PresentationConfig { LaserWidth = float.NaN }.Normalize( ).LaserWidth );
    }

    [Fact]
    public void AuthoredLaserSettingsRoundTripThroughTheStore( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-laser-config-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, """{"overlay":{"laserColor":"#2080ff","laserWidth":10,"laserHoldMs":3000,"laserFadeMs":0}}""" );

            var loaded = store.Load( );
            Assert.Empty( loaded.Issues );
            Assert.True( store.Save( loaded.Config ).Success );

            var saved = JsonNode.Parse( File.ReadAllText( paths.Config ) )!["overlay"]!;
            Assert.Equal( "#2080ff", saved["laserColor"]!.GetValue<string>( ) );
            Assert.Equal( 10, saved["laserWidth"]!.GetValue<float>( ) );
            Assert.Equal( 3000, saved["laserHoldMs"]!.GetValue<int>( ) );
            Assert.Equal( 0, saved["laserFadeMs"]!.GetValue<int>( ) );
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }
}
