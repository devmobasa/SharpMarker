using System.Diagnostics;
using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed partial class DaemonControlTests
{
    [Theory( Timeout = 10_000 )]
    [InlineData( false )]
    [InlineData( true )]
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    public void PendingFocusedOutputLookupCanBeHiddenOrStoppedWithoutOpening( bool stop )
    {
        using var tool = new FocusedOutputTool( );
        using var socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var display = NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", tool.MissingDisplay );
        using var daemon = UnpinnedDaemon( );
        BeginPendingLookup( daemon );
        tool.WaitForRequests( 1 );

        daemon.Handle( stop ? new StopRequested( ) : new ToggleRequested( TimeProvider.System.GetTimestamp( ) ) );
        daemon.ApplyLifecycleWithoutCompositor( );
        WaitForLookup( daemon );
        DrainLookup( daemon );

        Assert.Null( daemon.Overlay );
        Assert.IsNotType<ShowingState.FindingOutput>( daemon.CurrentShowing );
    }

    [Fact( Timeout = 10_000 )]
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    public void PendingFocusedOutputLookupUsesOnlyTheNewerShowingResult( )
    {
        using var tool = new FocusedOutputTool( );
        using var socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var display = NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", tool.MissingDisplay );
        using var daemon = UnpinnedDaemon( );
        BeginPendingLookup( daemon );
        tool.WaitForRequests( 1 );
        tool.Reply( 0, "OLD" );
        WaitForLookup( daemon );

        // The old result is already queued, but has not reached its owner when a newer show supersedes it.
        daemon.Handle( new ShowRequested( ) );
        DrainLookup( daemon );
        Assert.Null( daemon.Overlay );

        daemon.ApplyLifecycleWithoutCompositor( );
        tool.WaitForRequests( 2 );
        tool.Reply( 1, "TEST" );
        daemon.FinishLookup( );
        var overlay = daemon.Overlay;
        Assert.NotNull( overlay );
        Assert.Equal( "TEST", daemon.ShowingField( "_output" ) );
        WaitForLookup( daemon );
        DrainLookup( daemon );
        Assert.Same( overlay, daemon.Overlay );
    }

    private static Daemon UnpinnedDaemon( ) => new( prepare: ( _, store ) =>
    {
        var config = store.Load( ).Config;
        Assert.True( store.Save( config with { Overlay = config.Overlay with { PreferredOutput = null } } ).Success );
    } );

    [Theory( Timeout = 10_000 )]
    [InlineData( false )]
    [InlineData( true )]
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    public void FailedOrTimedOutFocusedOutputLookupOpensOnTheDefaultMonitor( bool timeout )
    {
        using var tool = new FocusedOutputTool( timeout ? "exec /bin/sleep 30" : "exit 7" );
        using var socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var display = NativeEnvironmentVariable.Set( "WAYLAND_DISPLAY", tool.MissingDisplay );
        using var daemon = UnpinnedDaemon( );
        daemon.Handle( new ShowRequested( ) );
        daemon.ApplyLifecycleWithoutCompositor( );
        daemon.FinishLookup( );
        daemon.PumpUntilShown( );

        Assert.NotNull( daemon.Overlay );
        Assert.Null( daemon.ShowingField( "_output" ) );
        Assert.Equal( "TEST", daemon.Controller.State.ActiveOutputName );
    }

    private static void BeginPendingLookup( Daemon daemon )
    {
        daemon.Handle( new ShowRequested( ) );
        var elapsed = Stopwatch.StartNew( );
        daemon.ApplyLifecycleWithoutCompositor( );

        Assert.True( elapsed.Elapsed < TimeSpan.FromSeconds( 1 ), "The owner must return while the focused-output helper still waits for its reply." );
        Assert.Null( daemon.Overlay );
    }

    private static void WaitForLookup( Daemon daemon ) =>
        Assert.True( daemon.Showing.OutputLookups.Wait( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );

    private static void DrainLookup( Daemon daemon ) => (( OwnerCompletionQueue<OwnerResult> ) daemon.Field( "_completions" )!).Drain( daemon.Handle );

    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    private sealed class FocusedOutputTool : IDisposable
    {
        private readonly StandInTool _tool;

        private readonly Dictionary<string, string?> _previous;

        internal FocusedOutputTool( string? body = null )
        {
            _tool = new( body ?? """
                                printf '%s\n' "$$" >> "$0.requests"
                                while [ ! -f "$0.$$" ]; do /bin/sleep 0.01; done
                                /bin/cat "$0.$$"
                                """, "hyprctl" );

            _previous = new[] { "PATH", "HYPRLAND_INSTANCE_SIGNATURE", "SWAYSOCK" }
                .ToDictionary( name => name, Environment.GetEnvironmentVariable );

            Environment.SetEnvironmentVariable( "PATH", _tool.Folder );
            Environment.SetEnvironmentVariable( "HYPRLAND_INSTANCE_SIGNATURE", "private-test" );
            Environment.SetEnvironmentVariable( "SWAYSOCK", null );
        }

        internal string MissingDisplay => Path.Combine( _tool.Folder, "missing-display" );

        internal void WaitForRequests( int count ) => Assert.True( SpinWait.SpinUntil( ( ) => Requests( ).Length >= count, TimeSpan.FromSeconds( 5 ) ) );

        internal void Reply( int index, string output )
        {
            var path = _tool.Path + "." + Requests( )[index];
            File.WriteAllText( path + ".tmp", "[{\"name\":\"" + output + "\",\"focused\":true}]" );
            File.Move( path + ".tmp", path );
        }

        private string[] Requests( ) => File.Exists( _tool.Path + ".requests" ) ? File.ReadAllLines( _tool.Path + ".requests" ) : [];

        public void Dispose( )
        {
            foreach ( var (name, value) in _previous )
            {
                Environment.SetEnvironmentVariable( name, value );
            }

            _tool.Dispose( );
        }
    }
}
