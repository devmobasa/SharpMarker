using SharpMarker.App;
using SharpMarker.Config;

namespace SharpMarker.App.Tests;

/// <summary>The overlay's file log names the product as its category, as every other place that names the app does.</summary>
public sealed class ApplicationLogTests
{
    [Fact]
    public void TheFileLogNamesTheProductAsItsCategory( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-app-log-" );
        try
        {
            var log = Path.Combine( root.FullName, "run.log" );
            var paths = new AppPaths( Path.Combine( root.FullName, "state" ), Path.Combine( root.FullName, "config" ), root.FullName,
                Path.Combine( root.FullName, "data" ) );

            // A state folder reached through a link is a startup warning, which the overlay's own logger writes.
            Directory.CreateDirectory( Path.GetDirectoryName( paths.StateDirectory )! );
            Directory.CreateSymbolicLink( paths.StateDirectory, Directory.CreateDirectory( Path.Combine( root.FullName, "shared" ) ).FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new AppConfig( ) ).Success );

            using ( TestApplication.Create( LaunchOptions.Parse( ["--active", "--log-file", log] ), paths, store, store.Load( ) ) )
            {
            }

            var lines = File.ReadAllLines( log );
            Assert.Contains( lines, line => line.Contains( $"] {BuildInfo.ProductName} (", StringComparison.Ordinal ) );
            Assert.DoesNotContain( lines, line => line.Contains( "SharpMarker.Next", StringComparison.Ordinal ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
