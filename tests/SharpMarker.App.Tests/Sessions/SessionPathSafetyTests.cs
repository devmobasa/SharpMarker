using System.Reflection;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
public sealed class SessionPathSafetyTests
{
    public static IEnumerable<object[]> Targets( ) => SessionPathFixture.Kinds.Select( kind => new object[] { kind } );

    public static IEnumerable<object[]> FileTargets( )
    {
        foreach ( var kind in SessionPathFixture.Kinds )
        {
            foreach ( var action in new[]
                     {
                         SessionFileAction.New, SessionFileAction.Open, SessionFileAction.SaveAs, SessionFileAction.Rename, SessionFileAction.Sanitized
                     } )
            {
                yield return [kind, action];
            }
        }
    }

    [Theory]
    [MemberData( nameof( Targets ) )]
    public void ExplicitSaveWritesTheDrawingThroughTheSelectedSpelling( string kind )
    {
        var root = Directory.CreateTempSubdirectory( "sm-save-paths-" );
        try
        {
            var target = new SessionPathFixture( root.FullName, kind );
            var drawing = SessionPathFixture.Drawing( );
            using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            using var persistence = new SessionPersistence( target.Target, TimeProvider.System, queue );
            persistence.Start( drawing.Session );
            foreach ( var asset in drawing.Assets )
            {
                persistence.InstallAsset( asset.Key, asset.Value );
            }

            persistence.Save( drawing.Session, force: true );
            persistence.Wait( );
            var completed = false;
            queue.Drain( result =>
            {
                using ( result )
                {
                    var saved = Assert.IsType<SaveCompleted>( result );
                    Assert.True( saved.Result.Success );
                    persistence.Accept( saved );
                    completed = true;
                }
            } );

            Assert.True( completed );
            AssertDrawing( target.Target, drawing.Assets.Single( ) );
            Assert.Empty( Directory.GetFiles( target.ActualDirectory, "*.tmp-*", SearchOption.AllDirectories ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [MemberData( nameof( FileTargets ) )]
    public void SessionFileOperationsPublishTheDestinationThroughTheSelectedSpelling( string kind, SessionFileAction action )
    {
        var root = Directory.CreateTempSubdirectory( "sm-operation-paths-" );
        try
        {
            var target = new SessionPathFixture( root.FullName, kind );
            var drawing = SessionPathFixture.Drawing( );
            if ( action == SessionFileAction.Open )
            {
                SessionPathFixture.Save( target.Target, drawing.Session, drawing.Assets );
            }

            var source = Path.Combine( root.FullName, "Source.wayscriber" );
            using var snapshot = new StoredSession( drawing.Session, 0, "Source.assets", DateTimeOffset.UtcNow );
            var input = new SessionFileInput( new( new( 1 ), action, action == SessionFileAction.Open ? target.Target : "Selected", drawing.Session ), source,
                snapshot, drawing.Assets, target.DirectoryPath, new( Path.Combine( root.FullName, "catalogue.json" ) ) );

            using var delivered = SessionFileWork.Run( input, TestContext.Current.CancellationToken );
            Assert.True( delivered.Result.Success, delivered.Result.Error?.ToString( ) );
            Assert.True( File.Exists( target.Target ) );
            if ( action != SessionFileAction.Sanitized )
            {
                AssertDrawing( action == SessionFileAction.Rename ? target.Target : source, drawing.Assets.Single( ) );
            }

            Assert.Empty( Directory.GetFiles( target.ActualDirectory, "*.tmp-*", SearchOption.AllDirectories ) );
            Assert.Equal( action is not (SessionFileAction.Rename or SessionFileAction.Sanitized), File.Exists( source ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [MemberData( nameof( Targets ) )]
    public void ReloadThenShutdownRecoversDrawingAndPixelsInTheRewriteProfile( string kind )
    {
        var root = Directory.CreateTempSubdirectory( "sm-reload-recovery-" );
        try
        {
            var target = new SessionPathFixture( root.FullName, kind );
            Directory.CreateDirectory( target.Target );
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var configuration = new ConfigurationStore( paths );
            var initial = new AppConfig
            {
                Daemon = new( ) { Tray = false },
                Overlay = new( ) { PreferredOutput = "TEST" },
                Session = new( ) { Path = target.Target, Save = false, RestoreOnStart = false }
            };

            Assert.True( configuration.Save( initial )
                .Success );

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof( ActiveApplication );
            var launch = LaunchOptions.Parse( ["--daemon", "--session", target.Target] );
            using var app = TestApplication.Create( launch, paths, configuration, configuration.Load( ) );

            var controller = ( InteractionController ) type.GetField( "_controller", flags )!.GetValue( app )!;
            var queue = ( OwnerCompletionQueue<OwnerResult> ) type.GetField( "_completions", flags )!.GetValue( app )!;
            var handle = new Action<OwnerResult>( app.Handle );
            using var server = new FakeWaylandCompositor( [
                .. FakeWaylandCompositor.OverlayGlobals( ),
                new( 105, "wl_output", 4, new( "TEST", 800, 600, 0, 0, 800,
                    600 ) )
            ] )
            { SurfaceSize = (800, 600) };

            var overlay = new WaylandOverlayRuntime( controller, _ => { }, _ => null, TimeProvider.System,
                Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, displayName: server.SocketPath );

            ShowingInternals.Install( app.Showing, overlay );
            for ( var i = 0; i < 30; i++ )
            {
                overlay.Step( queue, handle, TimeSpan.Zero );
                Thread.Sleep( 5 );
            }

            Assert.True( overlay.HasActivated );
            controller.Handle( new PointerButton( 0, new( 600, 500 ), MouseButton.Left, true, Modifiers.None ) );
            controller.Handle( new PointerMoved( 1, new( 700, 530 ), PointerButtons.Left, Modifiers.None ) );
            controller.Handle( new PointerButton( 2, new( 700, 530 ), MouseButton.Left, false, Modifiers.None ) );
            var image = SessionPathFixture
                .Drawing( )
                .Assets.Single( );

            var import = Assert.Single( controller
                .Execute( CommandNames.ImportImageScene )
                .Effects.OfType<OpenFileDialog>( ) );

            handle( new ServiceCompleted( import.Operation,
                OperationCompletion.Of( new ImportedImage( new( image.Key, "image/png", 1, 1, image.Value.Length ), image.Value, "Picture" ) ) ) );

            var latest = controller.State.Session;
            Assert.Single( latest.Document.Scenes.SelectMany( scene => scene.Shapes ) );
            Assert.True( configuration.Save( initial with { Session = initial.Session with { Save = true } } )
                .Success );

            handle( new ConfigChanged( configuration.Load( ) ) );
            Assert.True( controller.State.Config.Session.Save );
            queue.Post( new StopRequested( ) );

            Assert.Equal( 4, app.RunLoop( ) );

            var recovery = Assert.Single( Directory.GetFiles( paths.StateDirectory, "*.recovery-*.wayscriber" ) );
            AssertDrawing( recovery, image );
            using var recovered = new SessionStore( recovery );
            using var saved = recovered.Load( ).Value!;

            Assert.Equal( latest.Histories.Values.Sum( history => history.Undo.Length ), saved.Session.Histories.Values.Sum( history => history.Undo.Length ) );
            var otherDirectory = Directory.CreateDirectory( Path.Combine( root.FullName, "other-session" ) ).FullName;

            Assert.True( configuration.Save( initial with { Session = new( ) { Path = Path.Combine( otherDirectory, "Fresh.wayscriber" ) } } )
                .Success );

            using var reopened = TestApplication.Create( LaunchOptions.Parse( ["--daemon"] ), paths, configuration, configuration.Load( ) );

            var discovery = reopened.Sessions.Recoveries.Work;
            Assert.True( SpinWait.SpinUntil( ( ) => discovery.IsCompleted, TimeSpan.FromSeconds( 10 ) ) );
            Assert.False( discovery.IsFaulted, discovery.Exception?.ToString( ) );
            var reopenedQueue = ( OwnerCompletionQueue<OwnerResult> ) type.GetField( "_completions", flags )!.GetValue( reopened )!;
            var reopenedHandle = new Action<OwnerResult>( reopened.Handle );
            reopenedQueue.Drain( reopenedHandle );
            var notices = reopened.Sessions.Recoveries.Entries;
            Assert.Equal( recovery, Assert.Single( notices )
                .Path );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void InvalidSessionReloadKeepsTheAcceptedSessionSettingsAndDrawing( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-invalid-session-reload-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var configuration = new ConfigurationStore( paths );
            Assert.True( configuration.Save( new( )
            {
                Overlay = new( ) { PreferredOutput = "TEST" },
                Session = new( ) { Save = false, RestoreOnStart = false, Path = Path.Combine( root.FullName, "selected.wayscriber" ) }
            } )
                .Success );

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var type = typeof( ActiveApplication );
            using var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon"] ), paths, configuration, configuration.Load( ) );

            var controller = ( InteractionController ) type.GetField( "_controller", flags )!.GetValue( app )!;
            controller.Handle( new PointerButton( 0, new( 600, 500 ), MouseButton.Left, true, Modifiers.None ) );
            controller.Handle( new PointerMoved( 1, new( 700, 530 ), PointerButtons.Left, Modifiers.None ) );
            controller.Handle( new PointerButton( 2, new( 700, 530 ), MouseButton.Left, false, Modifiers.None ) );
            var original = controller.State.Session;
            Assert.Single( original.Document.Scenes.SelectMany( scene => scene.Shapes ) );
            var accepted = controller.State.Config.Session;
            File.WriteAllText( paths.Config, """{"schemaVersion":1,"overlay":{"preferredOutput":"TEST"},"session":{"save":true,"path":15}}""" );
            var handle = new Action<OwnerResult>( app.Handle );

            handle( new ConfigChanged( configuration.Load( ) ) );

            Assert.Equal( accepted, controller.State.Config.Session );
            Assert.Same( original, controller.State.Session );
            Assert.False( File.Exists( paths.DefaultSession ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Theory]
    [InlineData( "root" )]
    [InlineData( ".bak" )]
    [InlineData( ".lock" )]
    [InlineData( ".active.lock" )]
    [InlineData( "assets" )]
    public void AliasedSessionArtifactsCannotWriteOutsideTheSessionDuringSaveOrRecovery( string artifact )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-artifact-alias-" );
        try
        {
            var target = new SessionPathFixture( root.FullName, "normal" );
            var drawing = SessionPathFixture.Drawing( );
            SessionPathFixture.Save( target.Target, drawing.Session, drawing.Assets );
            var outside = new SessionPathFixture( Path.Combine( root.FullName, "outside" ), "normal" );
            var protectedFile = Path.Combine( outside.ActualDirectory, "untouched" );
            File.WriteAllText( protectedFile, "private bytes" );
            if ( artifact == "assets" )
            {
                var assets = Path.ChangeExtension( target.Target, ".assets" );
                var moved = Path.Combine( outside.ActualDirectory, "pixels" );
                Directory.Move( assets, moved );
                Directory.CreateSymbolicLink( assets, moved );
            }
            else
            {
                var path = target.Target + (artifact == "root" ? "" : artifact);
                File.Delete( path );
                File.CreateSymbolicLink( path, protectedFile );
            }

            var before = outside.Snapshot( );
            var recoveryDirectory = Path.Combine( root.FullName, "rewrite-state" );
            using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
            using var persistence = new SessionPersistence( target.Target, TimeProvider.System, queue, recoveryDirectory: recoveryDirectory );
            persistence.Start( drawing.Session );
            foreach ( var image in drawing.Assets )
            {
                persistence.InstallAsset( image.Key, image.Value );
            }

            persistence.Save( drawing.Session, force: true );
            var recovery = persistence.Finish( drawing.Session, result =>
            {
                using ( result )
                {
                    persistence.Accept( Assert.IsType<SaveCompleted>( result ) );
                }
            }, TimeSpan.FromSeconds( 5 ) );

            Assert.Equal( before, outside.Snapshot( ) );
            if ( recovery is not null )
            {
                Assert.Equal( recoveryDirectory, Path.GetDirectoryName( recovery ) );
                AssertDrawing( recovery, drawing.Assets.Single( ) );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static void AssertDrawing( string path, KeyValuePair<AssetId, byte[]> image )
    {
        using var store = new SessionStore( path );
        using var restored = store.Load( ).Value;

        Assert.NotNull( restored );
        Assert.Single( restored.Session.Document.Scenes.SelectMany( scene => scene.Shapes ) );
        Assert.Equal( image.Value, File.ReadAllBytes( Path.Combine( Path.GetDirectoryName( store.Path )!, restored.AssetsDir, image.Key.Sha256Hex ) ) );
    }
}
