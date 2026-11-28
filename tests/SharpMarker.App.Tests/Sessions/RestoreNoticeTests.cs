using System.Reflection;
using System.Runtime.InteropServices;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class RestoreNoticeTests
{
    [Fact]
    public void FailedSessionCompletionUsesAFriendlyReasonAndKeepsTheDrawing( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-notice-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" } } )
                .Success );

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            using var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon"] ), paths, store, store.Load( ) );

            var controller = ( InteractionController ) typeof( ActiveApplication ).GetField( "_controller", flags )!.GetValue( app )!;
            var before = controller.State.Session;
            var operation = controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations, true );
            var completion = new SessionFileDelivery( new( null, SessionOperationError.Io ), [], SessionFileAction.Open );
            var handle = new Action<OwnerResult>( app.Handle );
            handle( new ServiceCompleted( operation.Id, OperationCompletion.Of( completion ) ) );
            Assert.Equal( "Session operation failed: could not read or write session files", controller.State.Notices.Text );
            Assert.Same( before, controller.State.Session );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void CreatedSessionWithAnUnconfirmedFlushBecomesActiveAndSaysSo( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-unflushed-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" } } )
                .Success );

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            using var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon"] ), paths, store, store.Load( ) );

            var controller = ( InteractionController ) typeof( ActiveApplication ).GetField( "_controller", flags )!.GetValue( app )!;
            var persistence = typeof( ActiveApplication ).GetField( "_persistence", flags )!.GetValue( app )!;
            using var reservations = new SessionReservations( null );
            var created = new SessionOperations( reserveDestination: reservations.Reserve ).Create( Path.Combine( root.FullName, "Created.wayscriber" ) );
            Assert.True( created.Success );

            // The worker result for a root renamed into place whose directory flush then failed.
            var unflushed = created with { Error = SessionOperationError.SavedNotFlushed, SaveError = SaveError.Io };
            var operation = controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations, true );
            var completion = new SessionFileDelivery( unflushed, [], SessionFileAction.New ) { Reservations = reservations };
            var handle = new Action<OwnerResult>( app.Handle );
            handle( new ServiceCompleted( operation.Id, OperationCompletion.Of( completion ) ) );

            Assert.Equal( created.Active!.Value.Session.Info.Id, controller.State.Session.Info.Id );
            Assert.Equal( created.Active.Path, persistence
                .GetType( )
                .GetProperty( "ActivePath", flags )!.GetValue( persistence ) );

            Assert.Equal( "Session operation failed: publication could not be confirmed; check the saved copy before retrying", controller.State.Notices.Text );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>
    /// A New session refused because its name is taken hands back the current session, saved: not a new one, so, as for any session opened,
    /// the live desktop gives no configured colour back and the pen keeps the board's.
    /// </summary>
    [Fact]
    public void ARefusedNewSessionIsNotANewOne( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-refused-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var store = new ConfigurationStore( paths );
            Assert.True( store.Save( new( ) { Overlay = new( ) { PreferredOutput = "TEST" } } )
                .Success );

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            using var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon"] ), paths, store, store.Load( ) );

            var controller = ( InteractionController ) typeof( ActiveApplication ).GetField( "_controller", flags )!.GetValue( app )!;
            controller.Execute( CommandNames.ToggleBlackboard );
            var white = controller.State.Session.Tools.StyleFor( Domain.Tool.Pen ).Stroke;

            var path = Path.Combine( root.FullName, "Current.wayscriber" );
            using var reservations = new SessionReservations( null );
            Assert.True( reservations.Reserve( path ) );
            using var sessions = new SessionStore( path );
            Assert.True( sessions.Save( controller.State.Session, 0 )
                .Success );

            var current = sessions.Load( ).Value!;

            var operation = controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations, true );
            var refused = new SessionOperationResult( new( path, current ), SessionOperationError.DestinationExists );
            var handle = new Action<OwnerResult>( app.Handle );
            handle( new ServiceCompleted( operation.Id,
                OperationCompletion.Of( new SessionFileDelivery( refused, [], SessionFileAction.New ) { Reservations = reservations } ) ) );

            controller.Execute( CommandNames.ReturnToTransparent );

            Assert.Equal( white, controller.State.Session.Tools.StyleFor( Domain.Tool.Pen )
                .Stroke );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    public async Task InvalidSessionStartupNamesTheFileInADesktopNotificationAndLeavesItIntact( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-startup-notification-" );
        try
        {
            using var notifier = new StandInTool( "printf '%s\\n' \"$@\" > \"$SM_TEST_NOTIFICATION\"" );
            var tools = Directory.CreateDirectory( Path.Combine( root.FullName, "tools" ) );
            var copied = await new ProcessRunner( ).RunAsync( "install", ["-m", "700", notifier.Path, Path.Combine( tools.FullName, "notify-send" )],
                new( TimeSpan.FromSeconds( 2 ) ), cancellationToken: TestContext.Current.CancellationToken );

            Assert.True( copied.Success );
            var session = Path.Combine( root.FullName, "broken.wayscriber" );
            var config = Path.Combine( root.FullName, "config.json" );
            var receipt = Path.Combine( root.FullName, "notification.txt" );
            File.WriteAllText( session, "broken JSON" );
            File.WriteAllText( config, "{\"schemaVersion\":1}" );
            var host = Path.GetFullPath( Path.Combine( RuntimeEnvironment.GetRuntimeDirectory( ), "..", "..", "..", "dotnet" ) );
            var result = await new ProcessRunner( ).RunAsync( host,
                [typeof( LaunchOptions ).Assembly.Location, "--active", "--config", config, "--session", session],
                new( TimeSpan.FromSeconds( 10 ), ErrorBytes: 16384 ), cancellationToken: TestContext.Current.CancellationToken,
                environment: new Dictionary<string, string?>
                {
                    ["PATH"] = tools.FullName,
                    ["XDG_STATE_HOME"] = root.FullName,
                    ["XDG_CONFIG_HOME"] = root.FullName,
                    ["XDG_DATA_HOME"] = root.FullName,
                    ["WAYLAND_DISPLAY"] = "unavailable-test-display",
                    ["DBUS_SESSION_BUS_ADDRESS"] = "unix:path=/nonexistent-test-bus",
                    ["SM_TEST_NOTIFICATION"] = receipt
                } );

            Assert.Equal( 1, result.ExitCode );
            Assert.Contains( session, result.Error );
            Assert.True( File.Exists( receipt ), "An invalid session must be visible even when the app was launched without a terminal." );
            var message = File.ReadAllText( receipt );
            Assert.Contains( session, message );
            Assert.Contains( "move it aside", message );
            Assert.Equal( "broken JSON", File.ReadAllText( session ) );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void BrokenStartupSessionNamesTheFileAndARecoveryAction( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-restore-notice-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            Directory.CreateDirectory( paths.StateDirectory );
            File.WriteAllText( paths.DefaultSession, "broken JSON" );
            var store = new ConfigurationStore( paths );
            var error = Assert.Throws<SessionRestoreException>( ( ) =>
                TestApplication.Create( LaunchOptions.Parse( ["--daemon"] ), paths, store, store.Load( ) ) );

            Assert.Contains( paths.DefaultSession, error.Message );
            Assert.Contains( "move it aside", error.Message );
            Assert.DoesNotContain( "InvalidJson", error.Message );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
