using System.Reflection;
using System.Runtime.InteropServices;
using global::Wayland;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class WaylandDispatchBridgeTests
{
    private static readonly Type LibWaylandType = typeof( WaylandDisplay )
        .Assembly.GetTypes( )
        .Single( type => type.Name == "LibWayland" );

    [Fact]
    public void DispatcherIsAnUnmanagedEntryPointSoGcCanWalkThroughNativeFrames( )
    {
        var dispatcher = LibWaylandType.GetMethod( "WlProxyDispatcher", BindingFlags.NonPublic | BindingFlags.Static );

        Assert.NotNull( dispatcher );
        Assert.NotNull( dispatcher.GetCustomAttribute<UnmanagedCallersOnlyAttribute>( ) );
    }

    [Theory( Timeout = 10_000 )]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public async Task HandlerFailuresCrossTheRealNativeDispatcherAndAreNotReplayed( int failureCount )
    {
        await Task.Yield( );
        using var compositor = new FakeWaylandCompositor( Enumerable
            .Range( 1, failureCount )
            .Select( name => new FakeGlobal( ( uint ) name, "wl_output", 4 ) )
            .ToArray( ) );

        using var inheritedSocket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var display = WaylandDisplay.Connect( compositor.SocketPath, NullLogger.Instance );
        var registry = display.CreateRegistry( );
        var listener = new ThrowingRegistryListener( );
        registry.Events = listener;

        try
        {
            var thrown = Record.Exception( ( ) => display.Roundtrip( ) );

            Assert.Equal( failureCount, listener.Failures.Count );
            if ( failureCount == 1 )
            {
                Assert.Same( listener.Failures[0], thrown );
            }
            else
            {
                Assert.Equal( listener.Failures, Assert.IsType<AggregateException>( thrown )
                    .InnerExceptions );
            }

            Assert.True( display.Roundtrip( ) >= 0 );
            Assert.Equal( failureCount, listener.Failures.Count );
            Assert.Null( compositor.Failure );
        }
        finally
        {
            registry.DestroyProxy( );
        }
    }

    [Fact( Timeout = 10_000 )]
    public void RegistriesOnSeparateConnectionsKeepTheirCallbacksDuringAndAfterADiagnosticRead( )
    {
        using var firstServer = new FakeWaylandCompositor( new FakeGlobal( 1, "wl_output", 4 ) );
        using var secondServer = new FakeWaylandCompositor( new FakeGlobal( 1, "wl_seat", 7 ) );
        using var inheritedSocket = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );
        using var first = WaylandDisplay.Connect( firstServer.SocketPath, NullLogger.Instance );
        using var second = WaylandDisplay.Connect( secondServer.SocketPath, NullLogger.Instance );
        var firstRegistry = first.CreateRegistry( );
        var firstListener = new RecordingRegistryListener( );
        firstRegistry.Events = firstListener;

        try
        {
            Assert.True( first.Roundtrip( ) >= 0 );
            var secondRegistry = second.CreateRegistry( );
            var secondListener = new RecordingRegistryListener( );
            secondRegistry.Events = secondListener;

            try
            {
                Assert.True( second.Roundtrip( ) >= 0 );
                firstServer.AnnounceGlobal( new FakeGlobal( 2, "wl_seat", 7 ) );
                Assert.True( first.Roundtrip( ) >= 0 );
                Assert.Equal( ["wl_output", "wl_seat"], firstListener.Interfaces );
                Assert.Equal( ["wl_seat"], secondListener.Interfaces );
            }
            finally
            {
                secondRegistry.DestroyProxy( );
            }

            firstServer.RemoveGlobal( 2 );
            firstServer.AnnounceGlobal( new FakeGlobal( 3, "wl_shm", 1 ) );
            Assert.True( first.Roundtrip( ) >= 0 );
            Assert.Equal( ["wl_output", "wl_seat", "wl_shm"], firstListener.Interfaces );
            Assert.Equal( [2u], firstListener.Removed );
            Assert.All( firstListener.Threads, thread => Assert.Equal( Environment.CurrentManagedThreadId, thread ) );
            Assert.Null( firstServer.Failure );
            Assert.Null( secondServer.Failure );
        }
        finally
        {
            firstRegistry.DestroyProxy( );
        }
    }

    private sealed class RecordingRegistryListener : WlRegistry.IEvents
    {
        public List<string> Interfaces { get; } = [];

        public List<uint> Removed { get; } = [];

        public List<int> Threads { get; } = [];

        public void OnGlobal( uint name, string @interface, uint version )
        {
            Interfaces.Add( @interface );
            Threads.Add( Environment.CurrentManagedThreadId );
        }

        public void OnGlobalRemove( uint name )
        {
            Removed.Add( name );
            Threads.Add( Environment.CurrentManagedThreadId );
        }
    }

    private sealed class ThrowingRegistryListener : WlRegistry.IEvents
    {
        public List<Exception> Failures { get; } = [];

        public void OnGlobal( uint name, string @interface, uint version )
        {
            var failure = new InvalidOperationException( $"Handler failed for global {name}." );
            Failures.Add( failure );

            throw failure;
        }

        public void OnGlobalRemove( uint name ) => throw new NotSupportedException( );
    }
}
