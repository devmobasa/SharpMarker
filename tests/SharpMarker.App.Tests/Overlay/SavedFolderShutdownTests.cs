using System.Diagnostics;
using System.Runtime.Versioning;
using SharpMarker.App;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;
using ConfigEnvironment = SharpMarker.Config.EnvironmentNames;

namespace SharpMarker.App.Tests;

[Collection( "Native overlay" )]
[SupportedOSPlatform( "linux" )]
public sealed class SavedFolderShutdownTests
{
    private const string Mapped = "wl_surface.attach buffer";

    private const string Unmapped = "wl_surface.attach null";

    private const int PollMilliseconds = 10;

    private const int OutputWidthPixels = 800;

    private const int OutputHeightPixels = 600;

    private const uint OutputGlobal = 105;

    private static readonly TimeSpan OwnerTimeout = TimeSpan.FromSeconds( 10 );

    private static readonly TimeSpan HeldReplyInterval = TimeSpan.FromMilliseconds( 500 );

    [Theory]
    [InlineData( 0u )]
    [InlineData( 2u )]
    public async Task OneShotUnmapsAndWaitsForTheSavedFolderPortalReply( uint response )
    {
        using var bus = PrivateBus.Start( );
        await using var portal = await FakePortal.StartAsync( bus.Address, FakeBehavior.RespondWhenReleased( response ) );

        using var server = new FakeWaylandCompositor( [
            .. FakeWaylandCompositor.OverlayGlobals( ),
            new( OutputGlobal, "wl_output", 4, new( "TEST", OutputWidthPixels, OutputHeightPixels, 0, 0, OutputWidthPixels, OutputHeightPixels ) )
        ] )
        { SurfaceSize = (OutputWidthPixels, OutputHeightPixels) };

        var root = Directory.CreateTempSubdirectory( "sm-saved-folder-shutdown-" );
        var file = Path.Combine( root.FullName, "saved.png" );
        var log = Path.Combine( root.FullName, "overlay.log" );
        File.WriteAllBytes( file, [] );

        using var cleanup = new CancellationTokenSource( );
        var previousBus = Environment.GetEnvironmentVariable( ConfigEnvironment.DBUSSESSIONBUSADDRESS );
        Environment.SetEnvironmentVariable( ConfigEnvironment.DBUSSESSIONBUSADDRESS, bus.Address );
        var owner = Task.Factory.StartNew( ( ) => RunOneShot( file, log, server.SocketPath, cleanup.Token ), CancellationToken.None,
            TaskCreationOptions.LongRunning, TaskScheduler.Default );

        try
        {
            var cancel = TestContext.Current.CancellationToken;
            var call = await WaitForPendingUnmapAsync( server, portal, owner, cancel );
            Assert.Equal( "OpenDirectory", call.Method );
            Assert.Equal( file, call.Descriptor );
            Assert.False( call.Writable );
            await Assert.ThrowsAsync<TimeoutException>( ( ) => owner.WaitAsync( HeldReplyInterval, cancel ) );

            portal.ReleaseReply( );

            Assert.Equal( 0, await owner.WaitAsync( OwnerTimeout, cancel ) );
            Assert.Single( portal.OpenUriCalls );
            Assert.False( portal.Closed.IsCompleted );
            AssertPortalOutcome( response, file, log );
        }
        finally
        {
            portal.ReleaseReply( );
            cleanup.Cancel( );
            try
            {
                await owner.WaitAsync( OwnerTimeout, CancellationToken.None );
            }
            finally
            {
                Environment.SetEnvironmentVariable( ConfigEnvironment.DBUSSESSIONBUSADDRESS, previousBus );
                root.Delete( true );
            }
        }
    }

    private static int RunOneShot( string file, string log, string display, CancellationToken cleanup )
    {
        using var socket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var wayland = NativeEnvironmentVariable.Set( ConfigEnvironment.WAYLANDDISPLAY, display );
        using var app = new DaemonControlTests.Daemon( launch: ["--active", "--log-file", log] );
        var queue = ( OwnerCompletionQueue<OwnerResult> ) app.Field( "_completions" )!;
        using var stop = cleanup.Register( ( ) => queue.Post( new StopRequested( ) ) );

        var participants = ( IOwnerParticipant[] ) app.Field( "_participants" )!;
        app.Field( "_participants", ( IOwnerParticipant[] ) [.. participants, new OpenWhenShown( app, file )] );

        return app.RunLoop( );
    }

    private static async Task<OpenUriCall> WaitForPendingUnmapAsync( FakeWaylandCompositor server, FakePortal portal, Task owner, CancellationToken cancel )
    {
        var clock = Stopwatch.StartNew( );
        while ( !owner.IsCompleted && clock.Elapsed < OwnerTimeout && !UnmappedWithRequest( ) )
        {
            await Task.Delay( PollMilliseconds, cancel );
        }

        Assert.Contains( Mapped, server.Requests );
        Assert.Contains( Unmapped, server.Requests );
        Assert.False( owner.IsCompleted );

        return Assert.Single( portal.OpenUriCalls );

        bool UnmappedWithRequest( ) => server.Requests.Contains( Unmapped ) && portal.OpenUriCalls.Count > 0;
    }

    private static void AssertPortalOutcome( uint response, string file, string log )
    {
        var text = File.ReadAllText( log );
        var refusal = $"Could not open the folder of {file}";
        if ( response == 0 )
        {
            Assert.DoesNotContain( refusal, text, StringComparison.Ordinal );
        }
        else
        {
            Assert.Contains( $"{refusal}: The file manager did not open the folder.", text, StringComparison.Ordinal );
        }
    }

    private sealed class OpenWhenShown( DaemonControlTests.Daemon app, string file ) : IOwnerParticipant
    {
        public void AfterStep( )
        {
            if ( app.Overlay is { HasActivated: true } && !app.Showing.Stopped )
            {
                app.Run( Outcome.With( new OpenFolder( file ) ) );
            }
        }
    }
}
