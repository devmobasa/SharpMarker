using System.Collections.Immutable;
using System.Threading.Channels;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class WaylandMonitorDiscoveryTests
{
    [Theory( Timeout = 15_000 )]
    [InlineData( 4u, "DP-1", "Fake DP-1" )]
    [InlineData( 2u, "xdg-DP-1", "Fake xdg-DP-1" )]
    public async Task DiscoveryReportsHotplugAndGeometryWithoutBindingInputOrCreatingSurfaces( uint version, string name, string description )
    {
        using var compositor = new FakeWaylandCompositor(
            new FakeGlobal( 1, "wl_compositor", 4 ), new FakeGlobal( 2, "wl_shm", 1 ), new FakeGlobal( 3, "wl_seat", 5 ),
            new FakeGlobal( 4, "zxdg_output_manager_v1", 3 ),
            new FakeGlobal( 5, "wl_output", version, new( "DP-1", 2880, 1620, -1920, 0, 1920, 1080 ) ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var ended = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var snapshots = Channel.CreateUnbounded<ImmutableArray<ConnectedMonitor>>( );
        var watch = Watch( compositor, snapshots.Writer, ended.Token );
        try
        {
            var first = await Until( snapshots.Reader, outputs => outputs.Length == 1, ended.Token );
            Assert.Equal( name, first[0].Name );
            Assert.Equal( description, first[0].Description );
            Assert.Equal( ("Fake", "Monitor"), (first[0].Make, first[0].Model) );
            Assert.Equal( 1.5, first[0].Scale );
            Assert.Equal( -1920, first[0].Logical.Left );
            Assert.True( first[0].HasLogicalGeometry );

            using var quiet = new CancellationTokenSource( TimeSpan.FromMilliseconds( 400 ) );
            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => snapshots.Reader.WaitToReadAsync( quiet.Token ).AsTask( ) );

            compositor.SendGlobal( new( 6, "wl_output", 4, new( "HDMI-A-1", 1280, 720, 0, 0, 1280, 720 ) ) );
            var connected = await Until( snapshots.Reader, outputs => outputs.Length == 2 && outputs.All( output => output.HasLogicalGeometry ), ended.Token );
            Assert.Equal( [name, "HDMI-A-1"], connected.Select( output => output.Name ) );

            compositor.RemoveGlobal( 6 );
            await Until( snapshots.Reader, outputs => outputs.Length == 1, ended.Token );
            compositor.SendGlobal( new( 7, "wl_output", 4, new( "HDMI-A-1", 1280, 720, 0, 0, 1280, 720 ) ) );
            var reconnected = await Until( snapshots.Reader, outputs => outputs.Length == 2, ended.Token );
            Assert.Contains( reconnected, output => output.Name == "HDMI-A-1" && output.Id == 7 );
            Assert.DoesNotContain( compositor.Requests, request => request.StartsWith( "bind wl_seat", StringComparison.Ordinal ) );
            Assert.DoesNotContain( compositor.Requests, request => request.Contains( "create_surface", StringComparison.Ordinal ) );
            Assert.Null( compositor.Failure );
        }
        finally
        {
            await StopAsync( ended, watch );
        }
    }

    /// <summary>A version 1 output has no done event, so metadata its xdg-output sends in a later batch is published on its own.</summary>
    [Fact( Timeout = 15_000 )]
    public async Task AVersionOneOutputPublishesTheDescriptionAnXdgOutputManagerSendsLater( )
    {
        using var compositor = new FakeWaylandCompositor( new FakeGlobal( 5, "wl_output", 1, new( "DP-1", 1920, 1080, 0, 0, 1920, 1080 ) ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var ended = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var snapshots = Channel.CreateUnbounded<ImmutableArray<ConnectedMonitor>>( );
        var watch = Watch( compositor, snapshots.Writer, ended.Token );
        try
        {
            var first = await Until( snapshots.Reader, outputs => outputs.Length == 1, ended.Token );
            Assert.Null( first[0].Description );

            compositor.SendGlobal( new( 4, "zxdg_output_manager_v1", 3 ) );
            var described = await Until( snapshots.Reader, outputs => outputs is [{ Description: "Fake xdg-DP-1" }], ended.Token );

            Assert.Equal( ("Fake", "Monitor"), (described[0].Make, described[0].Model) );
            Assert.Null( compositor.Failure );
        }
        finally
        {
            await StopAsync( ended, watch );
        }
    }

    /// <summary>
    /// A connected version 1 output does not make another output's update public before that output's done event, and a snapshot that a
    /// removal publishes shows each remaining output as of its own last done.
    /// </summary>
    [Fact( Timeout = 15_000 )]
    public async Task AnOutputsUpdateIsPublishedOnlyAtItsOwnDone( )
    {
        using var compositor = new FakeWaylandCompositor( new FakeGlobal( 5, "wl_output", 1, new( "DP-1", 1920, 1080, 0, 0, 1920, 1080 ) ),
            new FakeGlobal( 6, "wl_output", 4, new( "HDMI-A-1", 1280, 720, 0, 0, 1280, 720 ) ) );
        using var inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var ended = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
        var snapshots = Channel.CreateUnbounded<ImmutableArray<ConnectedMonitor>>( );
        var watch = Watch( compositor, snapshots.Writer, ended.Token );
        try
        {
            await Until( snapshots.Reader, outputs => outputs.Length == 2, ended.Token );

            FakeOutputMessages.SendScale( compositor, "HDMI-A-1", 3, commit: false );
            using var quiet = new CancellationTokenSource( TimeSpan.FromMilliseconds( 400 ) );
            await Assert.ThrowsAnyAsync<OperationCanceledException>( ( ) => snapshots.Reader.WaitToReadAsync( quiet.Token ).AsTask( ) );

            compositor.RemoveGlobal( 5 );
            var remaining = await Until( snapshots.Reader, outputs => outputs.Length == 1, ended.Token );
            Assert.Equal( 2, Assert.Single( remaining ).Scale );

            FakeOutputMessages.SendDone( compositor, "HDMI-A-1" );
            var committed = await Until( snapshots.Reader, outputs => outputs is [{ Scale: 3 }], ended.Token );

            Assert.Equal( "HDMI-A-1", committed[0].Name );
            Assert.Null( compositor.Failure );
        }
        finally
        {
            await StopAsync( ended, watch );
        }
    }

    private static Task Watch( FakeWaylandCompositor compositor, ChannelWriter<ImmutableArray<ConnectedMonitor>> snapshots, CancellationToken stop ) =>
        Task.Run( ( ) => WaylandMonitorDiscovery.Watch( outputs => snapshots.TryWrite( outputs ), stop, compositor.SocketPath ), stop );

    private static async Task StopAsync( CancellationTokenSource ended, Task watch )
    {
        ended.Cancel( );
        try
        {
            await watch;
        }
        catch ( OperationCanceledException ) when ( ended.IsCancellationRequested )
        {
        }
    }

    private static async Task<ImmutableArray<ConnectedMonitor>> Until( ChannelReader<ImmutableArray<ConnectedMonitor>> reader,
        Func<ImmutableArray<ConnectedMonitor>, bool> accepts, CancellationToken stop )
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource( stop );
        deadline.CancelAfter( TimeSpan.FromSeconds( 5 ) );
        while ( true )
        {
            var outputs = await reader.ReadAsync( deadline.Token );
            if ( accepts( outputs ) )
            {
                return outputs;
            }
        }
    }
}
