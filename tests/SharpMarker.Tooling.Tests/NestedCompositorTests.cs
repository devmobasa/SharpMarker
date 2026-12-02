using System.Net.Sockets;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class NestedCompositorTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public void PreparationDoesNotInheritOrConnectToTheOwnerCompositor( )
    {
        using var output = new TemporaryDirectory( );
        using var nested = new NestedCompositor( output.Root,
            new Dictionary<string, string>
            {
                ["PATH"] = "/usr/bin:/bin",
                ["WAYLAND_DISPLAY"] = "owner",
                ["DBUS_SESSION_BUS_ADDRESS"] = "unix:path=/owner/bus",
                ["HYPRLAND_INSTANCE_SIGNATURE"] = "owner"
            }, width: 3840, height: 2160, scale: 5.0 / 3 );

        Assert.False( nested.Environment.ContainsKey( "WAYLAND_DISPLAY" ) );
        Assert.False( nested.Environment.ContainsKey( "HYPRLAND_INSTANCE_SIGNATURE" ) );
        Assert.StartsWith( "unix:path=" + nested.Root, nested.Environment["DBUS_SESSION_BUS_ADDRESS"] );
        Assert.Contains( "output=\"TEST\"", nested.Configuration );
        Assert.Contains( "3840x2160@60", nested.Configuration );
        Assert.DoesNotContain( "owner", nested.Configuration );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task FailedStartupRemovesThePrivateProfileAndRetainsItsLogs( )
    {
        using var output = new TemporaryDirectory( );
        var nested = new NestedCompositor( output.Root, new Dictionary<string, string> { ["PATH"] = "/usr/bin:/bin" } );
        var root = nested.Root;
        await Assert.ThrowsAsync<IOException>( ( ) => nested.Start( weston: "/bin/false", cancellation: TestContext.Current.CancellationToken,
            socketDirectory: Path.Combine( output.Root, "sockets" ), lockDirectory: output.Root ) );

        nested.Dispose( );
        Assert.False( Directory.Exists( root ) );
        Assert.True( File.Exists( Path.Combine( output.Root, "weston.trace" ) ) );
    }

    [Theory]
    [InlineData( "X0", "0", false )]
    [InlineData( "X12", "12", false )]
    [InlineData( "X12_", "12", false )]
    [InlineData( "X12", "12", true )]
    [Trait( "Category", "Linux" )]
    public async Task AnUnlockedXDisplayRefusesStartupWithoutChangingItsSocketOrStartingChildren( string name, string display, bool lockedNeighbor )
    {
        using var output = new TemporaryDirectory( );
        var sockets = Directory.CreateDirectory( Path.Combine( output.Root, "sockets" ) ).FullName;

        var locks = Directory.CreateDirectory( Path.Combine( output.Root, "locks" ) ).FullName;

        using var neighbor = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        if ( lockedNeighbor )
        {
            neighbor.Bind( new UnixDomainSocketEndPoint( Path.Combine( sockets, "X1" ) ) );
            File.WriteAllText( Path.Combine( locks, ".X1-lock" ), "preserved lock" );
        }

        using var socket = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        var path = Path.Combine( sockets, name );
        socket.Bind( new UnixDomainSocketEndPoint( path ) );
        using var nested = new NestedCompositor( Path.Combine( output.Root, "logs" ), new Dictionary<string, string>( ) );

        var error = await Assert.ThrowsAsync<ProofFailure>( ( ) => nested.Start( weston: "/bin/false",
            cancellation: TestContext.Current.CancellationToken, socketDirectory: sockets, lockDirectory: locks ) );

        Assert.Equal( $"display :{display} has a socket but no lock; refusing to start an owned compositor that could take it over", error.Message );
        Assert.Contains( path, Directory.GetFiles( sockets ) );
        Assert.Equal( lockedNeighbor ? 2 : 1, Directory.GetFiles( sockets )
            .Length );

        Assert.Equal( lockedNeighbor ? new[] { Path.Combine( locks, ".X1-lock" ) } : [], Directory.GetFileSystemEntries( locks ) );
        if ( lockedNeighbor )
        {
            Assert.Equal( "preserved lock", File.ReadAllText( Path.Combine( locks, ".X1-lock" ) ) );
        }

        Assert.Empty( Directory.GetFiles( nested.Output ) );
        using var client = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        socket.Listen( 1 );
        client.Connect( new UnixDomainSocketEndPoint( path ) );
    }

    [Theory]
    [InlineData( "X0", ".X0-lock" )]
    [InlineData( "X12_", ".X12-lock" )]
    [InlineData( "Xnotes", null )]
    [InlineData( "X", null )]
    [InlineData( "X12__", null )]
    [InlineData( null, null )]
    [Trait( "Category", "Linux" )]
    public async Task LockedDisplaysAndUnrelatedEntriesPassTheGuardWithoutChanges( string? name, string? lockName )
    {
        using var output = new TemporaryDirectory( );
        var sockets = Directory.CreateDirectory( Path.Combine( output.Root, "sockets" ) ).FullName;

        var locks = Directory.CreateDirectory( Path.Combine( output.Root, "locks" ) ).FullName;

        using var socket = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        var path = name is null ? null : Path.Combine( sockets, name );
        if ( path is not null )
        {
            socket.Bind( new UnixDomainSocketEndPoint( path ) );
        }

        if ( lockName is not null )
        {
            File.WriteAllText( Path.Combine( locks, lockName ), "preserved lock" );
        }

        using var nested = new NestedCompositor( Path.Combine( output.Root, "logs" ), new Dictionary<string, string>( ) );

        await Assert.ThrowsAsync<IOException>( ( ) => nested.Start( weston: "/bin/false",
            cancellation: TestContext.Current.CancellationToken, socketDirectory: sockets, lockDirectory: locks ) );

        Assert.True( File.Exists( Path.Combine( nested.Output, "weston.trace" ) ) );
        Assert.Equal( path is null ? [] : new[] { path }, Directory.GetFiles( sockets ) );
        Assert.Equal( lockName is null ? [] : new[] { Path.Combine( locks, lockName ) }, Directory.GetFiles( locks ) );
        if ( lockName is not null )
        {
            Assert.Equal( "preserved lock", File.ReadAllText( Path.Combine( locks, lockName ) ) );
        }
    }

    [Theory]
    [InlineData( 0, 1080, 1 )]
    [InlineData( 1920, -1, 1 )]
    [InlineData( 1920, 1080, 0 )]
    public void InvalidOutputIsRejectedBeforeCreatingChildren( int width, int height, double scale )
    {
        using var output = new TemporaryDirectory( );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => new NestedCompositor( output.Root, new Dictionary<string, string>( ), width, height, scale ) );
        Assert.Empty( Directory.EnumerateFiles( output.Root ) );
    }
}
