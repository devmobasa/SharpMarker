using System.Runtime.InteropServices;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;
using Daemon = SharpMarker.App.Tests.DaemonControlTests.Daemon;

namespace SharpMarker.App.Tests;

public sealed class RestoreNoticeTests
{
    [Fact]
    public void FailedSessionCompletionUsesAFriendlyReasonAndKeepsTheDrawing( )
    {
        using var app = new Daemon( save: true, tray: true );
        var controller = app.Controller;
        var before = controller.State.Session;
        var operation = controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations, true );
        var completion = new SessionFileDelivery( new( null, SessionOperationError.Io ), [], SessionFileAction.Open );

        app.Handle( new ServiceCompleted( operation.Id, OperationCompletion.Of( completion ) ) );

        Assert.Equal( "Session operation failed: could not read or write session files", controller.State.Notices.Text );
        Assert.Same( before, controller.State.Session );
    }

    [Fact]
    public void CreatedSessionWithAnUnconfirmedFlushBecomesActiveAndSaysSo( )
    {
        using var app = new Daemon( save: true, tray: true );
        var controller = app.Controller;
        var paths = ( AppPaths ) app.Field( "_paths" )!;
        var persistence = ( SessionPersistence ) app.Field( "_persistence" )!;

        using var reservations = new SessionReservations( null );
        var path = Path.Combine( paths.StateDirectory, "Created.wayscriber" );
        var created = new SessionOperations( reserveDestination: reservations.Reserve ).Create( path );
        Assert.True( created.Success );

        // The worker result for a root renamed into place whose directory flush then failed.
        var unflushed = created with { Error = SessionOperationError.SavedNotFlushed, SaveError = SaveError.Io };
        var operation = controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations, true );
        var completion = new SessionFileDelivery( unflushed, [], SessionFileAction.New ) { Reservations = reservations };

        app.Handle( new ServiceCompleted( operation.Id, OperationCompletion.Of( completion ) ) );

        Assert.Equal( created.Active!.Value.Session.Info.Id, controller.State.Session.Info.Id );
        Assert.Equal( created.Active.Path, persistence.ActivePath );
        Assert.Equal( "Session operation failed: publication could not be confirmed; check the saved copy before retrying", controller.State.Notices.Text );
    }

    /// <summary>
    /// A New session refused because its name is taken hands back the current session, saved: not a new one, so, as for any session opened,
    /// the live desktop gives no configured colour back and the pen keeps the board's.
    /// </summary>
    [Fact]
    public void ARefusedNewSessionIsNotANewOne( )
    {
        using var app = new Daemon( save: true, tray: true );
        var controller = app.Controller;
        controller.Execute( CommandNames.ToggleBlackboard );
        var white = controller.State.Session.Tools.StyleFor( Domain.Tool.Pen ).Stroke;

        var paths = ( AppPaths ) app.Field( "_paths" )!;
        var path = Path.Combine( paths.StateDirectory, "Current.wayscriber" );
        using var reservations = new SessionReservations( null );
        Assert.True( reservations.Reserve( path ) );

        using var sessions = new SessionStore( path );
        Assert.True( sessions.Save( controller.State.Session, 0 )
            .Success );

        var current = sessions.Load( ).Value!;
        var operation = controller.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations, true );
        var refused = new SessionOperationResult( new( path, current ), SessionOperationError.DestinationExists );
        var completion = new SessionFileDelivery( refused, [], SessionFileAction.New ) { Reservations = reservations };

        app.Handle( new ServiceCompleted( operation.Id, OperationCompletion.Of( completion ) ) );
        controller.Execute( CommandNames.ReturnToTransparent );

        Assert.Equal( white, controller.State.Session.Tools.StyleFor( Domain.Tool.Pen )
            .Stroke );
    }

    [Fact]
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    public async Task AnInvalidSessionDoesNotEndTheStartupAndIsLeftIntact( )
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
            Assert.Contains( "Cannot open session " + session, System.Text.Encoding.UTF8.GetString( result.Output ) );
            Assert.DoesNotContain( session, result.Error );

            // The start goes on past the session and fails at the display, which this test does not have. The notification says only that.
            var notification = File.ReadAllText( receipt );
            Assert.Contains( "wl_display_connect returned null.", notification );
            Assert.DoesNotContain( session, notification );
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
            using var app = TestApplication.Create( LaunchOptions.Parse( ["--daemon"] ), paths, store, store.Load( ) );
            var controller = ( InteractionController ) typeof( ActiveApplication )
                .GetField( "_controller", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic )!
                .GetValue( app )!;

            var text = string.Join( " ", controller.Build( ).Select( node => (node.Payload as WidgetVisual)?.Label ) );
            Assert.Contains( Path.GetFileName( paths.DefaultSession ), text );
            Assert.Contains( "Open sessions", text );
            Assert.DoesNotContain( "InvalidJson", text );
            Assert.Equal( "broken JSON", File.ReadAllText( paths.DefaultSession ) );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
