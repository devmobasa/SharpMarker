using SharpMarker.App;
using SharpMarker.Config;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class FontDiagnosticTests
{
    [Fact]
    public void StartupCatalogueArrivalLogsTheAuthoredCycleIndex( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-font-startup-diagnostics-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            File.WriteAllText( paths.Config, """
                                             {"overlay":{"preferredOutput":"TEST"},"session":{"save":false,"restoreOnStart":false},
                                              "drawing":{"fontCycle":["Sans","","sans","Wayscriber missing test font 8109"]}}
                                             """ );

            var store = new ConfigurationStore( paths );
            var log = Path.Combine( root.FullName, "startup.log" );
            using ( var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon", "--log-file", log] ), paths, store, store.Load( ) ) )
            {
                app.Settings.ConfigureFonts( new FontCatalog( [] ) );
            }

            var diagnostic = Assert.Single( File.ReadAllLines( log ), line => line.Contains( "Font configuration issue:", StringComparison.Ordinal ) );
            Assert.Contains( "drawing.fontCycle.3: UnknownFont", diagnostic );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
