using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class SessionFileWorkTests
{
    [Fact]
    public void ASanitizedCopyNeedsNoAccessToTheUnusedSessionTarget( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-sanitized-unused-session-" );
        try
        {
            var loop = Path.Combine( root.FullName, "loop" );
            Directory.CreateSymbolicLink( loop, loop );
            var session = Scenario
                .Start( )
                .Press( 600, 500 )
                .Move( 700, 530 )
                .Release( ).Session;

            using var snapshot = new StoredSession( session, 0, "unused.assets", DateTimeOffset.UtcNow );
            var input = new SessionFileInput( new( new( 1 ), SessionFileAction.Sanitized, "Copy", session ), Path.Combine( loop, "session.wayscriber" ),
                snapshot, new Dictionary<AssetId, byte[]>( ), root.FullName, new( Path.Combine( root.FullName, "catalogue.json" ) ) );

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );

            Assert.True( delivered.Result.Success );
            Assert.True( File.Exists( Path.Combine( root.FullName, "Copy.wayscriber" ) ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( SessionFileAction.New )]
    [InlineData( SessionFileAction.SaveAs )]
    [InlineData( SessionFileAction.Rename )]
    [InlineData( SessionFileAction.Open )]
    [InlineData( SessionFileAction.Sanitized )]
    public void AnOwnedDestinationWithNoRootRefusesBeforeAnySessionDataIsWritten( SessionFileAction action )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-owned-destination-" );
        try
        {
            var path = Path.Combine( root.FullName, "Current.wayscriber" );
            var destination = Path.Combine( root.FullName, "Destination.wayscriber" );
            using var target = new SessionStore( destination );
            using var held = target.TryAcquireOwnership( );
            Assert.NotNull( held );
            var session = Scenario
                .Start( )
                .Press( 600, 500 )
                .Move( 700, 530 )
                .Release( ).Session;

            using var snapshot = new StoredSession( session, 0, "Current.assets", DateTimeOffset.UtcNow );
            var input = new SessionFileInput( new( new( 1 ), action, action == SessionFileAction.Open ? destination : "Destination", session ), path, snapshot,
                new Dictionary<AssetId, byte[]>( ), root.FullName, new( Path.Combine( root.FullName, "catalogue.json" ) ) );

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );
            var result = delivered.Result;
            using var active = result.Active?.Value;

            Assert.False( result.Success );
            Assert.Equal( SessionOperationError.Locked, result.Error );
            Assert.False( File.Exists( destination ) );
            Assert.False( File.Exists( path ) );
            Assert.Empty( Directory.GetDirectories( root.FullName ) );
            Assert.Equal( ["Destination.wayscriber.active.lock", "catalogue.json.lock"], Directory
                .GetFiles( root.FullName )
                .Select( Path.GetFileName )
                .Order( StringComparer.Ordinal ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( SessionFileAction.SaveAs )]
    [InlineData( SessionFileAction.Rename )]
    public void ASymlinkedSessionDirectoryCanBeAdoptedEditedAndAutosaved( SessionFileAction action )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-alias-" );
        try
        {
            var real = Path.Combine( root.FullName, "data" );
            Directory.CreateDirectory( real );
            var alias = Path.Combine( root.FullName, "alias" );
            Directory.CreateSymbolicLink( alias, real );
            var source = Path.Combine( real, "Current.wayscriber" );
            using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            using var persistence = new SessionPersistence( source, TimeProvider.System, queue );
            persistence.Restore( load: false );
            var session = Scenario
                .Start( )
                .Press( 600, 500 )
                .Move( 700, 530 )
                .Release( ).Session;

            persistence.Start( session );
            using var snapshot = persistence.RetainSnapshot( session );
            using var delivered =
                SessionFileWork.Run(
                    new( new( new( 1 ), action, "Destination", session ), source, snapshot, persistence.PendingAssets, alias,
                        new( Path.Combine( root.FullName, "catalogue.json" ) ), OwnedPath: persistence.OwnedPath ), TestContext.Current.CancellationToken );

            var result = delivered.Result;
            using var active = result.Active!.Value;
            Assert.True( result.Success );
            persistence.PrepareAdoption( result.Active.Path, delivered.TakeOwnership( ) );
            persistence.Adopt( result.Active );
            var edited = active.Session with { Info = active.Session.Info with { Name = "Edited after adoption" } };
            persistence.Observe( edited );
            persistence.Save( edited );
            persistence.Wait( );
            queue.Drain( completed =>
            {
                using ( completed )
                {
                    Assert.Null( persistence.Accept( Assert.IsType<SaveCompleted>( completed ) ) );
                }
            } );

            using var destination = new SessionStore( Path.Combine( real, "Destination.wayscriber" ) );
            using var restored = destination.Load( ).Value!;

            Assert.Equal( "Edited after adoption", restored.Session.Info.Name );
            Assert.Single( restored.Session.Document.Active.Shapes );
            Assert.Equal( destination.Path, persistence.ActivePath );
            Assert.Null( destination.TryAcquireOwnership( ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void ActualHideUnmapsImmediatelyWhileRenameCompletionIsHeldThenAdoptsBeforeSaving( )
    {
        var root = Directory.CreateTempSubdirectory( "sharp-hide-owner-" );
        try
        {
            var paths = new SharpMarker.Config.AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new SharpMarker.Config.ConfigurationStore( paths );
            Assert.True( store.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" } } )
                .Success );

            var type = typeof( ActiveApplication );
            const System.Reflection.BindingFlags flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
            using var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon", "--active"] ), paths, store, store.Load( ) );

            T Field<T>( string name ) => ( T ) type.GetField( name, flags )!.GetValue( app )!;

            void Invoke( string name ) => type.GetMethod( name, flags )!.Invoke( app, null );

            var controller = Field<InteractionController>( "_controller" );
            var queue = Field<OwnerCompletionQueue<OwnerResult>>( "_completions" );
            var handle = new Action<OwnerResult>( app.Handle );
            using var server = new FakeWaylandCompositor( [
                .. FakeWaylandCompositor.OverlayGlobals( ),
                new( 105, "wl_output", 4, new( "TEST", 320, 200, 0, 0, 320,
                    200 ) )
            ] )
            { SurfaceSize = (320, 200) };

            var overlay = new SharpMarker.Platform.Wayland.WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System,
                Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, displayName: server.SocketPath );

            ShowingInternals.Install( app.Showing, overlay );
            for ( var i = 0; i < 30; i++ )
            {
                overlay.Step( queue, handle, TimeSpan.Zero );
                Thread.Sleep( 5 );
            }

            Assert.True( overlay.HasActivated );
            controller.Execute( CommandNames.OpenSessionPanel );
            var outcome = controller.Handle( new KeyEvent( 0, KeyCode.ArrowDown, "", true, false, Modifiers.None ) );
            for ( var i = 0; i < 3; i++ )
            {
                controller.Handle( new KeyEvent( 0, KeyCode.ArrowDown, "", true, false, Modifiers.None ) );
            }

            controller.Handle( new KeyEvent( 0, KeyCode.Enter, "", true, false, Modifiers.None ) );
            controller.Handle( new TextCommit( 0, "Renamed", 0, 0 ) );
            outcome = controller.Handle( new KeyEvent( 0, KeyCode.Enter, "", true, false, Modifiers.None ) );
            var request = Assert.Single( outcome.Effects.OfType<SessionFileRequest>( ) );
            var persistence = Field<SessionPersistence>( "_persistence" );
            var source = persistence.ActivePath;
            using var snapshot = persistence.RetainSnapshot( request.Snapshot );
            using var delivered =
                SessionFileWork.Run( new( request, source, snapshot, persistence.PendingAssets, paths.SessionsDirectory, new( paths.Catalogue ),
                    OwnedPath: persistence.OwnedPath ), TestContext.Current.CancellationToken );

            var result = delivered.Result;
            Assert.True( result.Success );
            var destination = result.Active!.Path;
            app.Sessions.FileOperationStarted( request.Operation );
            var release = new Thread( ( ) =>
            {
                Thread.Sleep( 750 );
                var delivery = OperationCompletion.Of( delivered );
                queue.Post( new ServiceCompleted( request.Operation, delivery ) );
            } )
            { IsBackground = true };

            release.Start( );
            var elapsed = System.Diagnostics.Stopwatch.StartNew( );
            app.Showing.Hide( );
            var hideTime = elapsed.Elapsed;
            Assert.True( release.Join( TimeSpan.FromSeconds( 3 ) ) );
            Assert.True( hideTime < TimeSpan.FromMilliseconds( 200 ), "Hide waited for file publication: " + hideTime );
            Assert.Null( app.Showing.Overlay );
            queue.Drain( handle );
            Invoke( "AfterOwnerStep" );
            persistence.Wait( );
            queue.Drain( handle );
            Assert.Equal( "Session renamed to Renamed", controller.State.Notices.Text );
            Assert.Equal( destination, persistence.ActivePath );
            Assert.False( File.Exists( source ) );
            using var restored = new SessionStore( destination );
            using var saved = restored.Load( ).Value;

            Assert.Equal( "Renamed", saved!.Session.Info.Name );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void SwitchingPublishesCurrentEditsBeforeOpeningTheOtherSession( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-session-switch-" );
        try
        {
            var currentPath = Path.Combine( root.FullName, "Current.wayscriber" );
            var otherPath = Path.Combine( root.FullName, "Other.wayscriber" );
            using var current = new SessionStore( currentPath );
            using var original = current.Save( Session.Create( ), 0 ).Value;

            using var other = new SessionStore( otherPath );
            using var destination = other.Save( Session.Create( "Other" ), 0 ).Value;

            Assert.NotNull( original );
            Assert.NotNull( destination );
            var edited = original.Session with { Info = original.Session.Info with { Name = "Unsaved edits" } };
            using var snapshot = original with { Session = edited };
            var request = new SessionFileRequest( new( 1 ), SessionFileAction.Open, otherPath, edited );
            var input = new SessionFileInput( request, currentPath, snapshot, new Dictionary<AssetId, byte[]>( ), root.FullName,
                new( Path.Combine( root.FullName, "catalogue.json" ) ) );

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );
            var result = delivered.Result;
            using var active = result.Active?.Value;
            Assert.True( result.Success, result.Error?.ToString( ) );
            Assert.Equal( destination.Session.Info.Id, active!.Session.Info.Id );
            using var saved = current.Load( ).Value;

            Assert.Equal( "Unsaved edits", saved!.Session.Info.Name );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( SessionFileAction.New )]
    [InlineData( SessionFileAction.SaveAs )]
    [InlineData( SessionFileAction.Rename )]
    public void NamedOperationsSaveFirstAndPublishTheDurableDestination( SessionFileAction action )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-session-named-" );
        try
        {
            var path = Path.Combine( root.FullName, "Current.wayscriber" );
            using var store = new SessionStore( path );
            using var original = store.Save( Session.Create( "Current" ), 0 ).Value;

            Assert.NotNull( original );
            var edited = original.Session with { Info = original.Session.Info with { Name = "Current edits" } };
            using var snapshot = original with { Session = edited };
            var input = new SessionFileInput( new( new( 1 ), action, "Destination", edited ), path, snapshot, new Dictionary<AssetId, byte[]>( ),
                Path.Combine( root.FullName, "sessions" ), new( Path.Combine( root.FullName, "catalogue.json" ) ), Session.Create( "New default" ) );

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );
            var result = delivered.Result;
            using var active = result.Active?.Value;
            Assert.True( result.Success, result.Error?.ToString( ) );
            Assert.Equal( Path.Combine( root.FullName, "sessions", "Destination.wayscriber" ), result.Active!.Path );
            Assert.Equal( "Destination", active!.Session.Info.Name );
            Assert.Equal( action == SessionFileAction.New, result.Created );
            Assert.Equal( action != SessionFileAction.Rename, File.Exists( path ) );
            using var reloadedStore = new SessionStore( result.Active.Path );
            using var reloaded = reloadedStore.Load( ).Value;

            Assert.Equal( active.Session.Info.Id, reloaded!.Session.Info.Id );
            Assert.True( NativeFiles.IsLocked( path + ".active.lock" ) );
            Assert.Null( reloadedStore.TryAcquireOwnership( ) );
            using var completion = OperationCompletion.Of( delivered );
            completion.Dispose( );
            Assert.False( NativeFiles.IsLocked( path + ".active.lock" ) );
            using var released = reloadedStore.TryAcquireOwnership( );
            Assert.NotNull( released );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
