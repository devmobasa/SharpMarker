using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

/// <summary>
/// An overlay that does not open says why in a desktop notification, since nothing else shows that the key press arrived. Each failure is told
/// once until a showing succeeds, and a showing that was cancelled is no failure.
/// </summary>
[Collection( "Native overlay" )]
[SupportedOSPlatform( "linux" )]
public sealed class ShowFailureNotificationTests
{
    private const string RecordCall = "printf '%s ' \"$@\" | tr '\\n' ' ' >> \"$0.calls\"\nprintf '\\n' >> \"$0.calls\"\nprintf '73\\n'\n";

    private const string MissingDisplay = "/nonexistent/wayscriber-test-missing-display";

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds( 60 );

    [Theory]
    [InlineData( "en", "Could not open the overlay" )]
    [InlineData( "zh-CN", "无法打开叠层" )]
    public async Task ADaemonTellsAFailureOnceUntilAShowingSucceeds( string language, string title )
    {
        await using var notifier = new RecordedTool( 2, RecordCall );
        using var daemon = Daemon( notifier, language: language );

        FailToShow( daemon );
        FailToShow( daemon );
        WaitForCalls( notifier, 1 );
        daemon.ShowThroughApplication( );
        daemon.PumpUntilShown( );
        daemon.PumpUntil( ( ) => daemon.Overlay!.HasActivated );
        daemon.AfterOwnerStep( );
        daemon.Hide( );
        FailToShow( daemon );
        WaitForCalls( notifier, 2 );

        var calls = notifier.Tool.Calls( );
        Assert.All( calls, call => Assert.Contains( title, call, StringComparison.Ordinal ) );
        Assert.All( calls, call => Assert.Contains( "wayscriber --doctor", call, StringComparison.Ordinal ) );
        Assert.Contains( "--replace-id=73", calls[1], StringComparison.Ordinal );
    }

    /// <summary>Without a preferred monitor, the overlay is made only once the compositor told which one has focus.</summary>
    [Fact]
    public async Task AFailureAfterTheFocusLookupIsToldToo( )
    {
        await using var notifier = new RecordedTool( 1, RecordCall );
        using var daemon = Daemon( notifier, prepare: ( _, store ) =>
        {
            var config = store.Load( ).Config;
            Assert.True( store.Save( config with { Overlay = config.Overlay with { PreferredOutput = null } } ).Success );
        } );

        using var display = NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", MissingDisplay );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycleWithoutCompositor( );
        daemon.DrainUntil( ( ) => notifier.Tool.Calls( ).Length == 1 );

        Assert.Null( daemon.Overlay );
        Assert.Contains( "Could not open the overlay", notifier.Tool.Calls( )[0], StringComparison.Ordinal );
    }

    [Fact]
    public async Task ACancelledShowingIsNotTold( )
    {
        await using var notifier = new RecordedTool( 0, RecordCall );
        using var daemon = Daemon( notifier );
        ShowingInternals.Field( daemon.Showing, "_createOverlay",
            new Func<WaylandRuntimeOptions, string?, string?, WaylandOverlayRuntime>( ( _, _, _ ) => throw new OperationCanceledException( ) ) );

        FailToShow( daemon );

        Assert.DoesNotContain( OwnerJob.ShowNotice, daemon.Jobs.Unfinished );
        Assert.DoesNotContain( OwnerJob.Notification, daemon.Jobs.Unfinished );
        Assert.False( notifier.Tool.Called( ) );
    }

    [Fact]
    public async Task ShutdownWaitsForNotificationsFromBothSendPaths( )
    {
        const string slowRecord = "sleep 0.1\n" + RecordCall;
        await using var notifier = new RecordedTool( 2, slowRecord );
        using var daemon = Daemon( notifier );

        Notices( daemon ).Refused( "First refusal notice" );
        daemon.Handle( new RecentScreenshotChecked( "/nonexistent/wayscriber-missing-capture.png", 0, Found: false ) );
        Post( daemon, new StopRequested( ) );

        Assert.Equal( 0, daemon.RunLoop( ) );

        var calls = notifier.Tool.Calls( );
        Assert.Equal( 2, calls.Length );
        Assert.Contains( calls, call => call.Contains( "First refusal notice", StringComparison.Ordinal ) );
        Assert.Contains( calls, call => call.Contains( "This screenshot is no longer available.", StringComparison.Ordinal ) );
    }

    /// <summary>The compositor goes while the overlay opens. The daemon hides, and the user who still waits is told.</summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task AConnectionThatFailsWhileOpeningIsToldUnlessTheUserHidTheOverlay( bool hidden )
    {
        await using var notifier = new RecordedTool( hidden ? 0 : 1, RecordCall );
        using var daemon = Daemon( notifier );
        var output = new FakeGlobal( 105, "wl_output", 4, new( "TEST", 800, 600, 0, 0, 800, 600 ) );
        using ( var compositor = new FakeWaylandCompositor( [.. FakeWaylandCompositor.OverlayGlobals( ), output] ) )
        {
            using var socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
            using var display = NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", compositor.SocketPath );
            daemon.Handle( new ShowRequested( ) );
            daemon.ApplyLifecycleWithoutCompositor( );
            Assert.NotNull( daemon.Overlay );
        }

        if ( hidden )
        {
            daemon.Handle( new ToggleRequested( TimeProvider.System.GetTimestamp( ) + TimeProvider.System.TimestampFrequency ) );
        }

        var stopping = Task.Run( ( ) =>
        {
            SpinWait.SpinUntil( ( ) => daemon.Overlay is null, Patience );
            Post( daemon, new StopRequested( ) );
        }, TestContext.Current.CancellationToken );

        Assert.Equal( 0, daemon.RunLoop( ) );
        await stopping;

        Assert.Equal( hidden ? 0 : 1, notifier.Tool.Calls( ).Length );
    }

    /// <summary>A key binding starts such a launch, so its exit code and its log reach nobody. The notification is sent before it ends.</summary>
    [Theory]
    [InlineData( "en", "Wayscriber could not start" )]
    [InlineData( "zh-CN", "Wayscriber 无法启动" )]
    public async Task ALaunchWithoutTheDaemonTellsThatItCouldNotStart( string language, string title )
    {
        await using var notifier = new RecordedTool( 1, RecordCall );
        using var overlay = Daemon( notifier, language: language, launch: ["--active"] );
        using var display = NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", MissingDisplay );

        Assert.Equal( 1, overlay.RunLoop( ) );

        var call = Assert.Single( notifier.Tool.Calls( ) );
        Assert.Contains( title, call, StringComparison.Ordinal );
        Assert.Contains( "wayscriber --doctor", call, StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( OverlayExitReason.ActivationNotObserved, "en", "did not give the overlay the keyboard" )]
    [InlineData( OverlayExitReason.BuffersUnavailable, "en", "buffers" )]
    [InlineData( OverlayExitReason.ClosedByCompositor, "zh-CN", "合成器关闭了叠层" )]
    public async Task AnOverlayThatClosesBeforeItTakesInputSaysWhy( OverlayExitReason reason, string language, string expected )
    {
        await using var notifier = new RecordedTool( 1, RecordCall );
        using var daemon = Daemon( notifier, language: language );

        Notices( daemon ).Closed( reason );
        WaitForCalls( notifier, 1 );

        Assert.Contains( expected, notifier.Tool.Calls( )[0], StringComparison.Ordinal );
    }

    [Fact]
    public void OnlyAShowingStillWantedIsAwaited( )
    {
        using var lookup = new CancellationTokenSource( );

        Assert.True( new ShowingState.ShowQueued( ).IsAwaited );
        Assert.True( new ShowingState.FindingOutput( 1, lookup ).IsAwaited );
        Assert.True( new ShowingState.HideQueued( null, null, Reopen: true ).IsAwaited );
        Assert.False( new ShowingState.HideQueued( null, null, Reopen: false ).IsAwaited );
        Assert.False( new ShowingState.Hidden( ).IsAwaited );
        Assert.False( new ShowingState.Stopped( new ShowingState.ShowQueued( ) ).IsAwaited );
    }

    private static Daemon Daemon( RecordedTool notifier, string language = "en", string[]? launch = null,
        Action<Config.AppPaths, Config.ConfigurationStore>? prepare = null ) =>
        new( language: language, launch: launch, prepare: prepare, tools: TestDesktopTools.Create( ) with { Notifier = notifier.Tool.Path } );

    private static ShowNotices Notices( Daemon daemon ) => daemon.ShowNotices;

    private static void Post( Daemon daemon, OwnerResult result ) => daemon.Completions.Post( result );

    private static void FailToShow( Daemon daemon )
    {
        using var display = NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", MissingDisplay );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycleWithoutCompositor( );

        Assert.Null( daemon.Overlay );
    }

    private static void WaitForCalls( RecordedTool notifier, int count ) =>
        Assert.True( SpinWait.SpinUntil( ( ) => notifier.Tool.Calls( ).Length == count, Patience ) );
}
