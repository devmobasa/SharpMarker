using System.Net.Sockets;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>
/// A compositor that ends the connection says why just before it closes. Every wait on the connection reports that reason by the
/// interface, the object and the error's number, and never repeats the compositor's text, which can quote what a request held.
/// </summary>
[Collection( "Native environment" )]
public sealed class LostConnectionTests : IDisposable
{
    private const string CompositorText = "invalid title 'Private plan'";

    private readonly IDisposable _inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );

    public void Dispose( ) => _inherited.Dispose( );

    [Fact]
    public void AProtocolErrorEndsTheOwnerLoopWithItsObjectAndNumber( )
    {
        using var fixture = new RuntimeFixture( );
        var surface = fixture.Server.RequireOverlaySurface( );

        fixture.Server.EndWithError( surface, 3, CompositorText );
        var error = Assert.ThrowsAny<IOException>( fixture.Pump );

        Assert.EndsWith( $" The compositor reported protocol error 3 on wl_surface@{surface}.", error.Message );
        Assert.DoesNotContain( "Private", error.ToString( ) );
    }

    [Fact]
    public void AConnectionClosedWithoutAProtocolErrorEndsTheOwnerLoopWithTheSystemsNumber( )
    {
        using var fixture = new RuntimeFixture( );

        fixture.Server.Dispose( );
        var error = Assert.ThrowsAny<IOException>( fixture.Pump );

        Assert.EndsWith( " The connection to the compositor failed (errno 32).", error.Message );
    }

    [Fact]
    public void AnErrorOnTheDisplayItselfIsNamedToo( )
    {
        using var server = new FakeWaylandCompositor( );
        using var display = WaylandDisplay.Connect( server.SocketPath, NullLogger.Instance );
        display.Roundtrip( );

        server.EndWithError( 1, 1, CompositorText );

        Assert.Equal( "Step. The compositor reported protocol error 1 on wl_display@1.", display.Lost( "Step." ).Message );
    }

    /// <summary>libwayland has no interface to name once the client has destroyed the object, so the pointer to it is null.</summary>
    [Fact]
    public void AnErrorOnADestroyedObjectHasNoInterfaceToName( )
    {
        using var server = new FakeWaylandCompositor( );
        using var display = WaylandDisplay.Connect( server.SocketPath, NullLogger.Instance );
        var registry = display.CreateRegistry( );
        display.Roundtrip( );
        registry.DestroyProxy( );

        // The registry is the client's first object, after wl_display.
        server.EndWithError( 2, 5, CompositorText );

        Assert.Equal( "Step. The compositor reported protocol error 5 on a destroyed object.", display.Lost( "Step." ).Message );
    }

    [Fact]
    public void ALiveConnectionAddsNoReasonAndStaysUsable( )
    {
        using var server = new FakeWaylandCompositor( );
        using var display = WaylandDisplay.Connect( server.SocketPath, NullLogger.Instance );
        display.Roundtrip( );
        Assert.Equal( 0, display.PrepareRead( ) );

        Assert.Equal( "Step.", display.Lost( "Step." ).Message );

        Assert.True( display.Roundtrip( ) >= 0 );
    }

    /// <summary>A dead connection announces no globals, which once read as a compositor that lacks them.</summary>
    [Fact]
    public void AnErrorWhileTheGlobalsAreReadIsNotTakenForACompositorWithoutThem( )
    {
        using var listener = new BareListener( );
        Assert.True( WaylandConnection.TryCreate( NullLogger.Instance, listener.Path, out var connection, out var refusal ), refusal );
        using var owner = connection!;

        listener.Accept( ).EndWithError( 1, 0, CompositorText );
        var error = Assert.ThrowsAny<IOException>( ( ) => owner.Initialize( ) );

        Assert.EndsWith( " The compositor reported protocol error 0 on wl_display@1.", error.Message );
    }

    [Fact( Timeout = 10_000 )]
    public async Task TheReportOfTheGlobalsSaysWhyTheConnectionEnded( )
    {
        var stop = TestContext.Current.CancellationToken;
        using var listener = new BareListener( );
        var reading = Task.Run( ( ) => WaylandGlobals.Read( listener.Path, cancellationToken: stop ), stop );

        listener.Accept( ).EndWithError( 1, 2, CompositorText );
        var snapshot = await reading;

        Assert.False( snapshot.Connected );
        Assert.EndsWith( " The compositor reported protocol error 2 on wl_display@1.", snapshot.Error );
    }

    /// <summary>A display socket that accepts a client and answers nothing.</summary>
    private sealed class BareListener : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory( "sm-bare-wayland-" );

        private readonly Socket _socket = new( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );

        internal BareListener( )
        {
            Path = System.IO.Path.Combine( _directory.FullName, "wayland" );
            _socket.Bind( new UnixDomainSocketEndPoint( Path ) );
            _socket.Listen( 1 );
        }

        internal string Path { get; }

        internal Socket Accept( ) => _socket.Accept( );

        public void Dispose( )
        {
            _socket.Dispose( );
            _directory.Delete( true );
        }
    }
}
