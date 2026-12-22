using System.Reflection;
using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// Where a throw on the owner thread goes: a handler that fails while the daemon is hidden is logged and its result dropped, as while it
/// shows, so the daemon stays for its next activation; a loop that ends with an exception stops the showing before its shutdown runs.
/// </summary>
[Collection( "Native overlay" )]
public sealed class OwnerLoopFailureTests
{
    [Fact]
    public void AHandlerThatThrowsWhileHiddenLeavesTheDaemonRunning( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        Join( daemon, new FailingParticipant( ) );
        Post( daemon, new Fault( ) );
        Post( daemon, new StopRequested( ) );

        Assert.Equal( 0, daemon.RunLoop( ) );
        Assert.Null( daemon.Overlay );
    }

    /// <summary>
    /// The work after a step throws while a show waits for its output, and the output's answer arrives as the loop ends: the shutdown's drain
    /// finds the showing stopped and opens no overlay.
    /// </summary>
    [Fact]
    public void AnExceptionalLoopExitStopsTheShowingBeforeShutdownDrainsItsResults( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        var created = 0;
        ShowingInternals.Field( daemon.Showing, "_createOverlay", new Func<WaylandRuntimeOptions, string?, string?, WaylandOverlayRuntime>( ( _, _, _ ) =>
        {
            created++;

            throw new InvalidOperationException( "No overlay is made in this test." );
        } ) );

        using var lookup = new CancellationTokenSource( );
        ShowingInternals.Move( daemon.Showing, new ShowingState.FindingOutput( 1, lookup ) );
        Join( daemon, new FailingParticipant( afterStep: ( ) => Post( daemon, new FocusedOutputFound( 1, "TEST" ) ) ) );

        Assert.Equal( 1, daemon.RunLoop( ) );
        Assert.Equal( 0, created );
        Assert.True( daemon.Showing.Stopped );
        Assert.True( lookup.IsCancellationRequested );
    }

    /// <summary>
    /// The global shortcuts fail as shutdown ends them: the failure is logged, and the steps after it still run, so the board chosen in the
    /// tray is saved. The user asked for the stop, so the exit code is the one that the service unit does not restart for.
    /// </summary>
    [Fact]
    public void ADesktopIntegrationThatFailsToEndStillLetsTheFinalSaveRun( )
    {
        using var daemon = new DaemonControlTests.Daemon( save: true );
        daemon.Desktop.Shortcuts = FailingShortcuts( );
        daemon.Handle( new TrayRequested( new( "switch_board", BoardId.Whiteboard ) ) );
        daemon.Handle( new TrayRequested( new( "stop" ) ) );

        Assert.Equal( 4, daemon.RunLoop( ) );

        var path = (( SessionPersistence ) daemon.Field( "_persistence" )!).ActivePath;
        using var store = new SessionStore( path );
        using var saved = store.Load( ).Value!;

        Assert.Equal( BoardId.Whiteboard, saved.Session.Document.ActiveBoard.Id );
    }

    /// <summary>
    /// Neither the session nor its recovery copy can be written as the daemon stops. The overlay is gone, so a desktop notification says that
    /// the latest changes are lost, and why.
    /// </summary>
    [Fact]
    [SupportedOSPlatform( "linux" )]
    public async Task EditsThatNoFileCanKeepAreToldInADesktopNotification( )
    {
        await using var recorded = new RecordedTool( 1, "printf '%s\\n' \"$*\" >> \"$0.calls\"\n" );
        using var daemon = new DaemonControlTests.Daemon( save: true, tools: TestDesktopTools.Create( ) with { Notifier = recorded.Tool.Path } );
        var persistence = ( SessionPersistence ) daemon.Field( "_persistence" )!;
        persistence.RecoveryFileBytes = 1;
        Directory.CreateDirectory( persistence.ActivePath );
        daemon.Handle( new TrayRequested( new( "switch_board", BoardId.Whiteboard ) ) );
        daemon.Handle( new TrayRequested( new( "stop" ) ) );

        var status = daemon.RunLoop( );

        Assert.Equal( 4, status );
        var call = Assert.Single( recorded.Tool.Calls( ) );
        Assert.Contains( "Latest changes not saved", call, StringComparison.Ordinal );
        Assert.Contains( Path.GetFileName( persistence.ActivePath ), call, StringComparison.Ordinal );
    }

    /// <summary>The waits for background work are steps of their own: one that fails leaves the others to run, and work still busy is waited for.</summary>
    [Fact]
    public void AFailedWaitAtShutdownDoesNotSkipTheWaitsAfterIt( )
    {
        using var daemon = new DaemonControlTests.Daemon( );
        var onboarding = ( OnboardingStartup ) daemon.Field( "<Onboarding>k__BackingField" )!;
        var busy = Task.Delay( TimeSpan.FromSeconds( 1 ), TestContext.Current.CancellationToken );
        onboarding.LoadWork = Task.FromException( new IOException( "The onboarding load failed." ) );
        onboarding.ReleaseNoticeWork = busy;
        Post( daemon, new StopRequested( ) );

        var status = daemon.RunLoop( );

        Assert.True( busy.IsCompleted, "The shutdown did not wait for the release notice." );
        Assert.Equal( 4, status );
    }

    /// <summary>Global shortcuts that never contact a portal and throw when they are ended.</summary>
    private static Services.Shortcuts.GlobalShortcuts FailingShortcuts( )
    {
        var shortcuts = new Services.Shortcuts.GlobalShortcuts( null, Path.Combine( Path.GetTempPath( ), "no-such-entry.desktop" ), _ => { }, _ => { },
            Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance, Services.Shortcuts.ServiceText.English );

        var stop = ( CancellationTokenSource ) typeof( Services.Shortcuts.GlobalShortcuts ).GetField( "_stop", BindingFlags.Instance | BindingFlags.NonPublic )!
            .GetValue( shortcuts )!;

        stop.Token.Register( ( ) =>
        {
            throw new InvalidOperationException( "The shortcuts failed to end." );
        } );

        return shortcuts;
    }

    /// <summary>A wait in the disposal that fails is logged, and the disposal after it still runs: the workers close.</summary>
    [Fact]
    public void ADisposalWaitThatFailsLetsTheRestOfTheDisposalRun( )
    {
        var daemon = new DaemonControlTests.Daemon( );
        var onboarding = ( OnboardingStartup ) daemon.Field( "<Onboarding>k__BackingField" )!;
        onboarding.LoadWork = Task.FromException( new IOException( "The onboarding load failed." ) );
        var workers = daemon.Field( "_workers" )!;

        daemon.Dispose( );

        Assert.True( ( bool ) typeof( OperationWorkers ).GetField( "_closed", BindingFlags.Instance | BindingFlags.NonPublic )!.GetValue( workers )! );
    }

    /// <summary>Adds <paramref name="participant"/> after the application's own, as one more owner of results and work after each step.</summary>
    private static void Join( DaemonControlTests.Daemon daemon, IOwnerParticipant participant )
    {
        var participants = ( IOwnerParticipant[] ) daemon.Field( "_participants" )!;

        daemon.Field( "_participants", ( IOwnerParticipant[] ) [.. participants, participant] );
    }

    private static void Post( DaemonControlTests.Daemon daemon, OwnerResult result ) =>
        (( OwnerCompletionQueue<OwnerResult> ) daemon.Field( "_completions" )!).Post( result );

    /// <summary>A result only <see cref="FailingParticipant"/> takes.</summary>
    private sealed record Fault : OwnerResult;

    /// <summary>
    /// A participant whose handler throws, as any participant's could; with <paramref name="afterStep"/>, its work after each step does that
    /// and then throws, and it never lets the owner wait.
    /// </summary>
    private sealed class FailingParticipant( Action? afterStep = null ) : IOwnerParticipant
    {
        public bool TryHandle( OwnerResult result )
        {
            if ( result is Fault )
            {
                throw new InvalidOperationException( "The handler failed." );
            }

            return false;
        }

        public TimeSpan? NextDelay( ) => afterStep is null ? null : TimeSpan.Zero;

        public void AfterStep( )
        {
            if ( afterStep is null )
            {
                return;
            }

            afterStep( );

            throw new InvalidOperationException( "The work after a step failed." );
        }
    }
}
