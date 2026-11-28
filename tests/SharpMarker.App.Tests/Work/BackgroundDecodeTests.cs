using System.Reflection;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Foundation;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.Services.Images;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class BackgroundDecodeTests
{
    [Fact]
    public void ADecodeQueueTimeoutRemainsPendingInsteadOfBecomingAMissingImage( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-background-queue-" );
        ActiveApplication? app = null;
        using var entered = new ManualResetEventSlim( );
        using var release = new ManualResetEventSlim( );
        Task<int>? occupied = null;
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof( ActiveApplication );
            app = TestApplication.Create( LaunchOptions.Parse( ["--daemon"] ), paths, store, store.Load( ) );

            var decodes = app.Content.Decodes;
            var controller = ( InteractionController ) type.GetField( "_controller", flags )!.GetValue( app )!;
            var queue = ( OwnerCompletionQueue<OwnerResult> ) type.GetField( "_completions", flags )!.GetValue( app )!;
            var slot = app.Content.Codec;
            var handle = new Action<OwnerResult>( app.Handle );
            var png = ScenePngBuilder.Image( 32, 16, PngColor.Rgba, ( _, _ ) => SKColors.Blue );
            var admitted = ImageImporter.Admit( png, TestContext.Current.CancellationToken );
            var import = Assert.Single( controller
                .Execute( CommandNames.ImportImageScene )
                .Effects.OfType<OpenFileDialog>( ) );

            handle( new ServiceCompleted( import.Operation, OperationCompletion.Of( new ImportedImage( admitted.Asset!, png, "Background" ) ) ) );
            var asset = admitted.Asset!.Id;
            SetBackground( decodes, new BackgroundDecode.InFlight( asset ) );
            occupied = Task.Run( ( ) => slot.Run( TestContext.Current.CancellationToken, ( ) =>
            {
                entered.Set( );
                release.Wait( TestContext.Current.CancellationToken );

                return 1;
            } ), TestContext.Current.CancellationToken );

            Assert.True( entered.Wait( TimeSpan.FromSeconds( 2 ), TestContext.Current.CancellationToken ) );
            var request = Assert.Single( controller
                .DecodeBackground( asset )
                .Effects.OfType<DecodeBackgroundImage>( ) );

            decodes.StartBackground( request, null );
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 12 ) );
            while ( controller.State.Operations.IsBusy( OperationSlot.BackgroundDecode ) )
            {
                queue.Drain( handle );
                deadline.Token.ThrowIfCancellationRequested( );
                Thread.Sleep( 10 );
            }

            var deferred = Assert.IsType<BackgroundDecode.Deferred>( Background( decodes ) );
            Assert.True( deferred.Pending, "A busy codec is pending, not a missing asset" );
            Assert.Null( deferred.Requested );
            Assert.Equal( asset, deferred.Asset );
            Assert.NotNull( decodes.RetryAt );
            Assert.DoesNotContain( "could not be decoded", controller.State.Notices.Text ?? "" );
            release.Set( );
            Assert.True( SpinWait.SpinUntil( ( ) => occupied.IsCompleted, TimeSpan.FromSeconds( 2 ) ) );
            using var server = new FakeWaylandCompositor( [
                .. FakeWaylandCompositor.OverlayGlobals( ),
                new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                    200 ) )
            ] )
            { SurfaceSize = (320, 200) };

            var overlay = new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance,
                displayName: server.SocketPath );

            ShowingInternals.Install( app.Showing, overlay );
            SetBackground( decodes, deferred with { RetryAt = 0 } );
            decodes.ScheduleBackground( );
            Assert.True( controller.State.Operations.IsBusy( OperationSlot.BackgroundDecode ) );
            while ( controller.State.Operations.IsBusy( OperationSlot.BackgroundDecode ) )
            {
                queue.Drain( handle );
                deadline.Token.ThrowIfCancellationRequested( );
                Thread.Sleep( 10 );
            }

            Assert.IsType<BackgroundDecode.Ready>( Background( decodes ) );
            Assert.Null( decodes.RetryAt );
        }
        finally
        {
            release.Set( );

            // A failed check on the occupying task must still stop the app's workers and dispose it before the folder goes.
            try
            {
                if ( occupied is not null )
                {
                    Assert.True( SpinWait.SpinUntil( ( ) => occupied.IsCompleted, TimeSpan.FromSeconds( 2 ) ) );
                    Assert.Null( occupied.Exception );
                }
            }
            finally
            {
                FinishBackgroundWork( app );
                root.Delete( true );
            }
        }
    }

    [Fact]
    public void AnObjectImageDoesNotInvalidateTheReadyBackgroundAndRequestsItsOwnWorker( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-object-pixels-" );
        ActiveApplication? app = null;
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            var type = typeof( ActiveApplication );
            app = TestApplication.Create( LaunchOptions.Parse( ["--daemon"] ), paths, store, store.Load( ) );

            var decodes = app.Content.Decodes;
            var controller = ( InteractionController ) type.GetField( "_controller", flags )!.GetValue( app )!;
            var background = new AssetId( new string( 'a', 64 ) );
            var png = ScenePngBuilder.Image( 32, 16, PngColor.Rgba, ( _, _ ) => SKColors.Blue );
            var metadata = ImageImporter.Admit( png, TestContext.Current.CancellationToken ).Asset!;

            var id = metadata.Id;
            var image = new ImageShape
            {
                Id = ShapeId.New( ),
                Placement = new( new( 10, 20 ), 0 ),
                Size = new( 32, 16 ),
                Asset = id,
                Style = ToolSettings
                    .Create( )
                    .StyleFor( Tool.Image )
            };

            var paste = Assert.Single( controller
                .Execute( CommandNames.PasteShapes )
                .Effects.OfType<ReadPaste>( ) );

            var handle = new Action<OwnerResult>( app.Handle );
            handle( new ServiceCompleted( paste.Operation,
                OperationCompletion.Of<ShapeClipboardResult>( new PastedShapes( controller.State.Scene.Id, [image], [new( metadata, png )],
                    "image-test" ) ) ) );

            SetBackground( decodes, new BackgroundDecode.Ready( background ) );
            using var server = new FakeWaylandCompositor( [
                .. FakeWaylandCompositor.OverlayGlobals( ),
                new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                    200 ) )
            ] )
            { SurfaceSize = (320, 200) };

            var overlay = new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System, NullLogger.Instance,
                displayName: server.SocketPath );

            ShowingInternals.Install( app.Showing, overlay );
            decodes.ScheduleObjects( );
            var queue = ( OwnerCompletionQueue<OwnerResult> ) type.GetField( "_completions", flags )!.GetValue( app )!;
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
            deadline.CancelAfter( TimeSpan.FromSeconds( 5 ) );
            while ( controller.State.Operations.IsBusy( OperationSlot.ObjectDecode ) )
            {
                queue.Drain( handle );
                deadline.Token.ThrowIfCancellationRequested( );
                Thread.Sleep( 10 );
            }

            Func<AssetId, RasterPixels?> read = decodes.ReadPixels;
            var pixels = Assert.IsType<RasterPixels>( read( id ) );
            Assert.Equal( (32, 16), (pixels.Width, pixels.Height) );
            Assert.Equal( new byte[] { 255, 0, 0, 255 }, pixels
                .Bgra.Span[..4]
                .ToArray( ) );

            Assert.Equal( new BackgroundDecode.Ready( background ), Background( decodes ) );
        }
        finally
        {
            FinishBackgroundWork( app );
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFirstFrameOrRetiredNativeCacheIsPendingBeforeTheDecodeIsScheduled( bool retired )
    {
        var root = Directory.CreateTempSubdirectory( "sharp-background-owner-" );
        ActiveApplication? app = null;
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" } } )
                .Success );

            var type = typeof( ActiveApplication );
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            app = TestApplication.Create( LaunchOptions.Parse( ["--daemon"] ), paths, store, store.Load( ) );

            var decodes = app.Content.Decodes;
            var asset = new AssetId( new string( 'a', 64 ) );
            if ( retired )
            {
                SetBackground( decodes, new BackgroundDecode.Ready( asset ) );
            }

            Func<AssetId, RasterPixels?> read = decodes.ReadPixels;
            Assert.Null( read( asset ) );
            Assert.True( Background( decodes ).Pending, "The first paint must not identify an unscheduled decode as a missing image" );
            SetBackground( decodes, new BackgroundDecode.InFlight( asset ) );
            var controller = ( InteractionController ) type.GetField( "_controller", flags )!.GetValue( app )!;
            var request = Assert.Single( controller
                .DecodeBackground( asset )
                .Effects.OfType<DecodeBackgroundImage>( ) );

            var handle = new Action<OwnerResult>( app.Handle );
            handle( new ServiceCompleted( request.Operation, request.Fail( "Operation timed out" ) ) );
            Assert.False( Background( decodes ).Pending );
            Assert.Null( read( asset ) );
            Assert.False( Background( decodes ).Pending, "A completed failed decode remains missing and is not retried every frame" );
            var next = new AssetId( new string( 'b', 64 ) );
            controller.DecodeBackground( next );
            Assert.Null( read( next ) );
            handle( new ServiceCompleted( request.Operation, request.Fail( "Late old failure" ) ) );
            Assert.True( Background( decodes ).Pending, "A stale decode failure cannot clear the new asset's pending state" );
        }
        finally
        {
            FinishBackgroundWork( app );
            root.Delete( true );
        }
    }

    /// <summary>Constructor-only fixtures skip RunLoop, so join its workers before their private profile is deleted.</summary>
    private static void FinishBackgroundWork( ActiveApplication? app )
    {
        if ( app is null )
        {
            return;
        }

        var guard = TimeSpan.FromSeconds( TestTimeouts.HandshakeGuardSeconds );
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var workers = ( OperationWorkers ) typeof( ActiveApplication ).GetField( "_workers", flags )!.GetValue( app )!;
            workers.Finish( guard );
            ShutdownWait.For( app.Sessions.Recoveries.Work, guard );
            ShutdownWait.For( app.Settings.Work, guard );
        }
        finally
        {
            app.Dispose( );
        }
    }

    private static BackgroundDecode Background( ImageDecodeCoordinator decodes ) => ( BackgroundDecode ) BackgroundField( ).GetValue( decodes )!;

    private static void SetBackground( ImageDecodeCoordinator decodes, BackgroundDecode state ) => BackgroundField( ).SetValue( decodes, state );

    /// <summary>The background decode's state, which the coordinator keeps to itself.</summary>
    private static FieldInfo BackgroundField( ) => typeof( ImageDecodeCoordinator ).GetField( "_background", BindingFlags.Instance | BindingFlags.NonPublic )!;
}
