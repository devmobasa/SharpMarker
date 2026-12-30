using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Wayscriber.App;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Foundation;
using Wayscriber.Platform.Wayland;
using Wayscriber.Services.Images;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

[Collection( "Native overlay" )]
public sealed class CaptureAcquisitionTests
{
    [Fact]
    public void SelectedFileRestoresTheOverlayBeforeWaitingForTheOccupiedCodec( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-import-remap-" );
        using var entered = new ManualResetEventSlim( );
        using var release = new ManualResetEventSlim( );
        Task<int>? occupied = null;
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" }, Session = new( ) { Save = false } } )
                .Success );

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            using var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon", "--active"] ), paths, store, store.Load( ) );

            var controller = app.Controller;
            var queue = app.Completions;
            var slot = app.Content.Codec;
            var handle = new Action<OwnerResult>( app.Handle );
            using var server = new FakeWaylandCompositor( [
                .. FakeWaylandCompositor.OverlayGlobals( ),
                new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                    200 ) )
            ] )
            { SurfaceSize = (320, 200) };

            var overlay = new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance,
                displayName: server.SocketPath );

            ShowingInternals.Install( app.Showing, overlay );

            void PumpUntil( Func<bool> ready )
            {
                var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
                while ( !ready( ) && DateTime.UtcNow < deadline )
                {
                    overlay.Step( queue, handle, TimeSpan.Zero );
                    Thread.Sleep( 5 );
                }

                Assert.True( ready( ), string.Join( "\n", server.Requests ) );
            }

            PumpUntil( ( ) =>
                overlay.HasActivated &&
                server.Requests.Any( value => value.StartsWith( "wl_surface.attach ", StringComparison.Ordinal ) && value != "wl_surface.attach null" ) );

            var file = Path.Combine( root.FullName, "selected.png" );
            File.WriteAllBytes( file, ScenePngBuilder.Image( 32, 16, PngColor.Rgba, ( _, _ ) => SKColors.Blue ) );
            occupied = Task.Run( ( ) => slot.Run( TestContext.Current.CancellationToken, ( ) =>
            {
                entered.Set( );
                release.Wait( TestContext.Current.CancellationToken );

                return 1;
            } ), TestContext.Current.CancellationToken );

            Assert.True( entered.Wait( TimeSpan.FromSeconds( 2 ), TestContext.Current.CancellationToken ) );
            var request = Assert.Single( controller
                .Execute( CommandNames.ImportImageScene )
                .Effects.OfType<OpenFileDialog>( ) );

            var read = typeof( ContentTransfer ).GetMethod( "ReadChosenImage", flags )!.MakeGenericMethod( typeof( ImportedImage ) );
            Func<ImageAdmission, string, OperationCompletion<ImportedImage>> imported = ( admitted, name ) =>
                admitted is { Asset: { } asset, Png: { } png } ? new ImportedImage( asset, png, name ) : new OperationFailure( "Unreadable" );

            Func<CancellationToken, Task<OperationCompletion<ImportedImage>>> work = stop =>
                ( Task<OperationCompletion<ImportedImage>> ) read.Invoke( app.Content, [request.Operation, file, imported, stop] )!;

            app.BeginAcquisition( request.Operation, work, null, interactive: true );
            PumpUntil( ( ) =>
            {
                var requests = server.Requests.ToArray( );
                var hidden = Array.IndexOf( requests, "wl_surface.attach null" );

                return hidden >= 0 &&
                       requests
                           .Skip( hidden + 1 )
                           .Any( value => value.StartsWith( "wl_surface.attach ", StringComparison.Ordinal ) && value != "wl_surface.attach null" );
            } );

            var events = server.Requests.ToArray( );
            var unmapped = Array.IndexOf( events, "wl_surface.attach null" );
            Assert.True( unmapped >= 0 );
            Assert.Contains( events.Skip( unmapped + 1 ),
                value => value.StartsWith( "wl_surface.attach ", StringComparison.Ordinal ) && value != "wl_surface.attach null" );

            Assert.True( controller.State.Operations.IsBusy( OperationSlot.Import ),
                "Decode is still waiting, but the selected dialog no longer hides the overlay" );

            release.Set( );
            PumpUntil( ( ) => controller.State.Session.Document.Scenes.Any( scene => scene.Name == "selected" ) );
            Assert.Contains( controller.State.Session.Document.Scenes, scene => scene.Name == "selected" );

            FinishSettingsWrites( app );
        }
        finally
        {
            release.Set( );
            if ( occupied is not null )
            {
                Assert.True( SpinWait.SpinUntil( ( ) => occupied.IsCompleted, TimeSpan.FromSeconds( 2 ) ) );
                Assert.Null( occupied.Exception );
            }

            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( CommandNames.CaptureFullScreen, false )]
    [InlineData( CommandNames.CaptureActiveWindow, false )]
    [InlineData( CommandNames.CaptureSelection, true )]
    public void OnlyRegionSelectionUnmapsBeforeAcquisitionAndNoDesktopServiceIsInvoked( string command, bool interactive )
    {
        var root = Directory.CreateTempSubdirectory( "sharp-capture-owner-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( )
            {
                Overlay = new( ) { PreferredOutput = "TEST" },
                Capture = new( ) { RegionReview = false, AllowPortalFallback = false },
                Session = new( ) { Save = false }
            } )
                .Success );

            using var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon", "--active"] ), paths, store, store.Load( ) );

            var controller = app.Controller;
            var queue = app.Completions;
            var handle = new Action<OwnerResult>( app.Handle );
            using var server = new FakeWaylandCompositor( [
                .. FakeWaylandCompositor.OverlayGlobals( ),
                new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                    200 ) )
            ] )
            { SurfaceSize = (320, 200) };

            var overlay = new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance,
                displayName: server.SocketPath );

            ShowingInternals.Install( app.Showing, overlay );

            void PumpUntil( Func<bool> ready )
            {
                var deadline = DateTime.UtcNow + TimeSpan.FromSeconds( 10 );
                while ( !ready( ) && DateTime.UtcNow < deadline )
                {
                    overlay.Step( queue, handle, TimeSpan.Zero );
                    Thread.Sleep( 5 );
                }

                Assert.True( ready( ), string.Join( "\n", server.Requests ) );
            }

            PumpUntil( ( ) =>
                overlay.HasActivated &&
                server.Requests.Any( value => value.StartsWith( "wl_surface.attach ", StringComparison.Ordinal ) && value != "wl_surface.attach null" ) );

            Assert.True( overlay.HasActivated );
            Assert.DoesNotContain( "wl_surface.attach null", server.Requests );
            var request = Assert.Single( controller
                .Execute( command )
                .Effects.OfType<CaptureScreen>( ) );

            Assert.True( app.Capture.TryHandle( request ) );
            PumpUntil( ( ) => !controller.State.Operations.IsBusy( OperationSlot.Capture ) );
            Assert.Equal( interactive, server.Requests.Contains( "wl_surface.attach null" ) );

            FinishSettingsWrites( app );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>
    /// Finishes the settings writes that showing the overlay queued. These tests skip the loop shutdown that waits for them, and a write that
    /// lands while the profile folder is deleted fails the cleanup with "Directory not empty".
    /// </summary>
    private static void FinishSettingsWrites( ActiveApplication app ) =>
        ShutdownWait.For( app.Settings.Work, TimeSpan.FromSeconds( TestTimeouts.HandshakeGuardSeconds ) );
}
