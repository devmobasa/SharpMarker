using System.Reflection;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class MarkdownCaptureTests
{
    private const int SettingsWriteTimeoutSeconds = 10;

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void ActualWorkerPublishesProgressAndTheSavedFolderOrFailureWithoutExiting( bool fail )
    {
        var root = Directory.CreateTempSubdirectory( "sm-markdown-worker-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var folder = Path.Combine( root.FullName, "exports" );
            if ( fail )
            {
                File.WriteAllText( folder, "not a directory" );
            }

            var config = new AppConfig { Capture = new( ) { ScreenshotDirectory = folder, ExitAfterCapture = true } };
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( config ).Success );
            const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
            using var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon", "--exit-after-capture"] ), paths, store, store.Load( ) );

            var queue = ( OwnerCompletionQueue<OwnerResult> ) typeof( ActiveApplication ).GetField( "_completions", Flags )!.GetValue( app )!;
            var scenario = Scenario.Start( config ).Command( CommandNames.ToggleWhiteboard ).Command( CommandNames.NewScene )
                .Command( CommandNames.SaveBoardMarkdown );
            var request = Assert.Single( scenario.Effects.OfType<SaveBoardMarkdown>( ) );
            Assert.True( app.Capture.TryHandle( request ) );
            OperationCompletion<OperationMessage>? completed = null;
            var progress = new List<(int, int)>( );
            var deadline = DateTime.UtcNow.AddSeconds( 10 );
            while ( completed is null && DateTime.UtcNow < deadline )
            {
                queue.Drain( result =>
                {
                    using ( result )
                    {
                        if ( result is ServiceProgress update && update.Operation == request.Operation )
                        {
                            progress.Add( (update.Done, update.Total) );
                        }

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
                Assert.False( completion.TryGetValue( out _ ) );
                Assert.StartsWith( "The board could not be saved as Markdown: ", completion.Failure?.Describe( UiText.English ) );
            }
            else
            {
                Assert.True( completion.TryGetValue( out var message ) );
                Assert.False( message.Exit );
                Assert.Equal( [(1, 2), (2, 2)], progress );
                Assert.True( File.Exists( message.SavedPath ) );
                Assert.Equal( "board.md", Path.GetFileName( message.SavedPath ) );
                Assert.StartsWith( "Saved board as Markdown: ", message.Describe( UiText.English ) );
                Assert.Equal( 3, Directory.GetFiles( Path.GetDirectoryName( message.SavedPath! )! ).Length );
            }

            ShutdownWait.For( app.Settings.Work, TimeSpan.FromSeconds( SettingsWriteTimeoutSeconds ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
