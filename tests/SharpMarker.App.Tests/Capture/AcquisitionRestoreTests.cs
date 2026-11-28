using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Images;

namespace SharpMarker.App.Tests;

/// <summary>
/// An acquisition's worker waits for the overlay to show again before it goes on. With no overlay showing, as when a hide kept an export
/// whose pixels arrive later, nothing is left to restore: the worker goes on, rather than being told its restore was cancelled, which it
/// would report as a timeout and lose its pixels.
/// </summary>
public sealed class AcquisitionRestoreTests
{
    [Fact]
    public void AnAcquisitionCompletedWhileNoOverlayShowsLetsItsWorkerGoOn( )
    {
        var root = Directory.CreateTempSubdirectory( "wayscriber-restore-hidden-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( ) { Session = new( ) { Save = false } } )
                .Success );

            using var app = new ActiveApplication( LaunchOptions.Parse( ["--daemon"] ), paths, store, store.Load( ), ApplicationLanguages.Shipped,
                new ConfiguratorRunner( ).RunAsync, root.FullName, TestDesktopTools.Create( ) );

            bool? canceled = null;
            app.Capture.CompleteAcquisition( new OperationId( 1 ), value => canceled = value );

            Assert.False( canceled );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
