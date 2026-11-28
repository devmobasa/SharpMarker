using System.Reflection;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Operations;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.App.Tests;

/// <summary>App SVG publication keeps every file it saved; a later failure names those files and deletes none.</summary>
[Collection( "Native overlay" )]
public sealed class SvgBatchCaptureTests
{
    private const int OccupiedNames = 1000;

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void NumberedPagesKeepTheirNamesAndALaterFailureKeepsTheEarlierFile( bool fail )
    {
        var root = Directory.CreateTempSubdirectory( "sm-svg-batch-" );
        try
        {
            var folder = Path.Combine( root.FullName, "exports" );
            Directory.CreateDirectory( folder );
            if ( fail )
            {
                for ( var index = 0; index < OccupiedNames; index++ )
                {
                    var suffix = index == 0 ? "" : "_" + index;
                    File.WriteAllText( Path.Combine( folder, "Batch-2" + suffix + ".svg" ), "keep" );
                }
            }

            var config = new AppConfig
            {
                Overlay = new( ) { PreferredOutput = "TEST" },
                Capture = new( ) { ScreenshotDirectory = folder, PdfFilenameTemplate = "{scene}", ExitAfterCapture = true }
            };

            using var app = CreateApp( root.FullName, config );
            var snapshot = Session.Create( );
            var first = snapshot.Document.Active with { Name = "First" };
            var second = Scene.Create( "Second" ) with { Board = first.Board };
            snapshot = snapshot with { Document = snapshot.Document with { Scenes = [first, second] } };
            var view = new Viewport( new( 320, 240 ) );
            var request = new SaveSvg( new( 1 ), snapshot, [new( first.Id, view ), new( second.Id, view )], "Batch", "Board", true );
            Assert.True( app.Capture.TryHandle( request ) );

            using var completion = WaitForExport( app, request.Operation );
            if ( fail )
            {
                var saved = Path.Combine( folder, "Batch-1.svg" );
                Assert.False( completion.TryGetValue( out _ ) );
                Assert.Equal( [saved], Assert.IsType<SvgPagesKeptNotice>( completion.Failure?.Feedback ).Pages );
                Assert.True( File.Exists( saved ) );
                Assert.Equal( OccupiedNames + 1, Directory.GetFiles( folder ).Length );
                Assert.Equal( "keep", File.ReadAllText( Path.Combine( folder, "Batch-2.svg" ) ) );
            }
            else
            {
                Assert.True( completion.TryGetValue( out var message ) );
                Assert.True( message.Exit );
                Assert.Equal( Path.Combine( folder, "Batch-2.svg" ), message.SavedPath );
                Assert.Equal( "Saved 2 SVG files", message.Describe( UiText.English ) );
                Assert.True( File.Exists( Path.Combine( folder, "Batch-1.svg" ) ) );
                Assert.Equal( 2, Directory.GetFiles( folder ).Length );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static ActiveApplication CreateApp( string root, AppConfig config )
    {
        var paths = new AppPaths( root, root, root, root );
        var store = new ConfigurationStore( paths );
        Assert.True( store.Save( config ).Success );

        return TestApplication.Create( LaunchOptions.Parse( ["--daemon", "--exit-after-capture"] ), paths, store, store.Load( ) );
    }

    private static OperationCompletion<OperationMessage> WaitForExport( ActiveApplication app, OperationId operation )
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var queue = ( OwnerCompletionQueue<OwnerResult> ) typeof( ActiveApplication ).GetField( "_completions", flags )!.GetValue( app )!;
        OperationCompletion<OperationMessage>? completed = null;
        var deadline = DateTime.UtcNow.AddSeconds( 10 );
        while ( completed is null && DateTime.UtcNow < deadline )
        {
            queue.Drain( result =>
            {
                using ( result )
                {
                    if ( result is ServiceCompleted service && service.Operation == operation )
                    {
                        completed = Assert.IsType<OperationCompletion<OperationMessage>>( service.Take( ) );
                    }
                }
            } );

            TestContext.Current.CancellationToken.ThrowIfCancellationRequested( );
            Thread.Sleep( 10 );
        }

        return Assert.IsType<OperationCompletion<OperationMessage>>( completed );
    }
}
