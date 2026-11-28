using Microsoft.Extensions.Logging;
using SharpMarker.App;
using SharpMarker.App.Logging;

namespace SharpMarker.App.Tests;

public sealed class StartupTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void StartupNamesMissingImageObjectsAndShowsSharedDirectoryWarnings( bool sharedDirectory )
    {
        var root = Directory.CreateTempSubdirectory( "sm-startup-notice-" );
        try
        {
            var paths = new SharpMarker.Config.AppPaths( Path.Combine( root.FullName, "state" ), Path.Combine( root.FullName, "config" ), root.FullName,
                Path.Combine( root.FullName, "data" ) );

            if ( sharedDirectory )
            {
                Directory.CreateDirectory( Path.GetDirectoryName( paths.StateDirectory )! );
                var shared = Directory.CreateDirectory( Path.Combine( root.FullName, "shared" ) );
                Directory.CreateSymbolicLink( paths.StateDirectory, shared.FullName );
            }
            else
            {
                var session = SharpMarker.Domain.Session.Create( );
                var png = SharpMarker.TestSupport.ScenePngBuilder.Padded( 200, 1 );
                var id = new SharpMarker.Domain.AssetId( Convert.ToHexStringLower( System.Security.Cryptography.SHA256.HashData( png ) ) );
                session = session with
                {
                    Document = session.Document with
                    {
                        Assets = session.Document.Assets.Add( id, new( id, "image/png", 1, 1, png.Length ) ),
                        Scenes =
                        [
                            session.Document.Scenes[0] with
                            {
                                Shapes =
                                [
                                    new SharpMarker.Domain.ImageShape
                                    {
                                        Id = SharpMarker.Domain.ShapeId.New( ),
                                        Placement = default,
                                        Style = session.Tools.StyleFor( SharpMarker.Domain.Tool.Image ),
                                        Asset = id,
                                        Size = new( 10, 10 )
                                    }
                                ]
                            }
                        ]
                    }
                };

                SharpMarker.Config.Storage.FileOperations.Durable.CreatePrivateDirectory( paths.StateDirectory );
                using var store = new SharpMarker.Services.Persistence.SessionStore( paths.DefaultSession );
                using var saved = store.Save( session, 0, new Dictionary<SharpMarker.Domain.AssetId, byte[]> { [id] = png } ).Value;

                Assert.NotNull( saved );
                File.Delete( Path.Combine( paths.StateDirectory, "default.assets", id.Sha256Hex ) );
            }

            var configuration = new SharpMarker.Config.ConfigurationStore( paths );
            Assert.True( configuration.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" } } )
                .Success );

            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            using var app = TestApplication.Create( LaunchOptions.Parse( ["--active"] ), paths, configuration, configuration.Load( ) );

            var controller = ( InteractionController ) typeof( ActiveApplication ).GetField( "_controller", flags )!.GetValue( app )!;
            if ( sharedDirectory )
            {
                Assert.Contains( "shared directory", controller.State.Notices.Text!, StringComparison.OrdinalIgnoreCase );
                Assert.Contains( "permissions", controller.State.Notices.Text!, StringComparison.OrdinalIgnoreCase );
            }
            else
            {
                var nodes = controller.Build( );
                var text = string.Join( " ", nodes.Select( node => (node.Payload as WidgetVisual)?.Label ) );
                Assert.Contains( "1 session images missing", text, StringComparison.Ordinal );
                Assert.Contains( controller.Build( ), node => node.Payload is WidgetVisual { Label: "Retry" } );
                Assert.Null( controller.State.Notices.Text );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void AllocatorRespectsExplicitEnvironmentAndHandlesMissingGlibc( )
    {
        Assert.Equal( MallocTuningOutcome.SetByEnvironment,
            GlibcMallocTuning.FixMmapThreshold( "42", null, ( _, _ ) => throw new InvalidOperationException( "Environment must win" ) ) );

        Assert.Equal( MallocTuningOutcome.NotGlibc, GlibcMallocTuning.FixMmapThreshold( null, null, ( _, _ ) => throw new DllNotFoundException( ) ) );
    }

    [Fact]
    public void LoggingRotatesLargePreviousRunsAndFlushesTheCurrentRun( )
    {
        var root = Path.Combine( Path.GetTempPath( ), "next-log-" + Guid.NewGuid( ) );
        Directory.CreateDirectory( root );
        try
        {
            var path = Path.Combine( root, "overlay.log" );
            File.WriteAllText( path, new string( 'x', 5 * 1024 * 1024 + 1 ) );
            File.WriteAllText( path + ".1", "older" );
            using ( var logs = new FileLoggerProvider( path, LogLevel.Information, TimeProvider.System ) )
            {
                logs
                    .CreateLogger( "test" )
                    .LogInformation( "Current run" );
            }

            Assert.Equal( "older", File.ReadAllText( path + ".2" ) );
            Assert.Equal( 5 * 1024 * 1024 + 1, new FileInfo( path + ".1" ).Length );
            Assert.Contains( "Current run", File.ReadAllText( path ) );
        }
        finally
        {
            Directory.Delete( root, true );
        }
    }
}
