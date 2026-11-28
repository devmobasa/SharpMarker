using System.Reflection;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

public sealed class StorageNoticeTests
{
    [Theory]
    [InlineData( 512L * 1024 * 1024 - 1, false )]
    [InlineData( 512L * 1024 * 1024, true )]
    public void StartupWarnsAt512MiBWithoutReadingAssetContents( long bytes, bool warning )
    {
        var root = Directory.CreateTempSubdirectory( "sm-storage-notice-" );
        try
        {
            var path = Path.Combine( root.FullName, "Demo.wayscriber" );
            using ( var store = new SessionStore( path ) )
            {
                using var saved = store.Save( Session.Create( ), 0 ).Value;

                Assert.NotNull( saved );
                using var orphan = File.Create( Path.Combine( root.FullName, saved.AssetsDir, new string( 'a', 64 ) ) );
                orphan.SetLength( bytes ); // Sparse: prove byte accounting without allocating or decoding 512 MiB.
            }

            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var config = new ConfigurationStore( paths );
            Assert.True( config.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" } } )
                .Success );

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            using var app = TestApplication.Create( LaunchOptions.Parse( ["--active", "--session", path] ), paths, config, config.Load( ) );

            // Keep the native context on this thread while completing the shutdown wait this constructor-only test skips.
            var discovery = app.Sessions.Recoveries.Work;
            ShutdownWait.For( discovery, TimeSpan.FromSeconds( 10 ) );

            var controller = ( InteractionController ) typeof( ActiveApplication ).GetField( "_controller", flags )!.GetValue( app )!;
            var nodes = controller.Build( );
            var text = string.Join( " ", nodes.Select( node => (node.Payload as WidgetVisual)?.Label ) );
            Assert.Equal( warning, text.Contains( "512 MiB", StringComparison.Ordinal ) );
            if ( warning )
            {
                Assert.Contains( "Open sessions", text, StringComparison.Ordinal );
                Assert.DoesNotContain( "Demo.assets", text, StringComparison.Ordinal );
                Assert.Null( controller.State.Notices.Text );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }
}
