using System.Reflection;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class PdfCaptureExitTests
{
    [Theory]
    [InlineData( CommandNames.SaveScenePdf, true, false )]
    [InlineData( CommandNames.SaveBoardPdf, true, false )]
    [InlineData( CommandNames.SaveAllScenesPdf, true, false )]
    [InlineData( CommandNames.SaveBoardPdf, false, false )]
    [InlineData( CommandNames.SaveBoardPdf, null, false )]
    [InlineData( CommandNames.SaveBoardPdf, true, true )]
    public void PdfDeliveryUsesTheExplicitExitOverrideOnlyAfterSuccess( string command, bool? exit, bool fail )
    {
        var root = Directory.CreateTempSubdirectory( "sm-pdf-exit-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var folder = Path.Combine( root.FullName, "exports" );
            if ( fail )
            {
                File.WriteAllText( folder, "not a directory" );
            }

            var config = new AppConfig
            {
                Overlay = new( ) { PreferredOutput = "TEST" },
                Capture = new( ) { ScreenshotDirectory = folder, ExitAfterCapture = true }
            };

            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( config )
                .Success );

            var args = exit is null ? new[] { "--daemon" } : ["--daemon", exit.Value ? "--exit-after-capture" : "--no-exit-after-capture"];
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            using var app = TestApplication.Create( LaunchOptions.Parse( args ), paths, store, store.Load( ) );

            var queue = ( OwnerCompletionQueue<OwnerResult> ) typeof( ActiveApplication ).GetField( "_completions", flags )!.GetValue( app )!;
            var scenario = Scenario
                .Start( config )
                .Press( 600, 500 )
                .Move( 700, 530 )
                .Release( )
                .Command( command );

            var request = Assert.Single( scenario.Effects.OfType<SavePdf>( ) );
            Assert.True( app.Capture.TryHandle( request ) );
            OperationCompletion<OperationMessage>? completed = null;
            var deadline = DateTime.UtcNow.AddSeconds( 10 );
            while ( completed is null && DateTime.UtcNow < deadline )
            {
                queue.Drain( result =>
                {
                    using ( result )
                    {
                        if ( result is ServiceCompleted service && service.Operation == request.Operation )
                        {
                            completed = Assert.IsType<OperationCompletion<OperationMessage>>( service.Take( ) );
                        }
                    }
                } );

                TestContext.Current.CancellationToken.ThrowIfCancellationRequested( );
                Thread.Sleep( 10 );
            }

            using var completion = Assert.IsType<OperationCompletion<OperationMessage>>( completed );
            if ( fail )
            {
                Assert.NotNull( completion.Failure );
                Assert.False( completion.TryGetValue( out _ ) );
            }
            else
            {
                Assert.True( completion.TryGetValue( out var message ) );
                Assert.Equal( exit == true, message.Exit );
                Assert.True( File.Exists( message.SavedPath ) );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }
}
