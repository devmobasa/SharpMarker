using System.Net.Sockets;
using System.Runtime.Versioning;
using SharpMarker.Services.Processes;

namespace SharpMarker.Services.Tests;

/// <summary>The compositor a daemon was started in has ended only when its own listening socket is closed, whatever happened to the file.</summary>
[SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class DisplaySocketTests : IDisposable
{
    private const string Name = "wayland-7";

    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds( 5 );

    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory( "sm-display-" );

    private string SocketPath => Path.Combine( _root.FullName, Name );

    public void Dispose( ) => _root.Delete( true );

    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void AClosedSocketIsLostUntilAnotherCompositorListensThere( bool absolute )
    {
        var first = Listen( );
        var display = Remember( absolute ? SocketPath : Name );
        Assert.NotNull( display );
        Assert.False( display.HasEnded );
        Assert.False( display.IsLost );

        first.Dispose( );
        Assert.True( WaitUntilEnded( display ) );
        Assert.True( display.IsLost );

        File.Delete( SocketPath );
        using var second = Listen( );
        Assert.True( display.HasEnded );
        Assert.False( display.IsLost );
    }

    /// <summary>A cleaner of old files, or another compositor that takes the name, does not end the compositor that still runs.</summary>
    [Fact]
    public void ADeletedOrReplacedFileDoesNotEndACompositorThatStillListens( )
    {
        using var first = Listen( );
        var display = Remember( SocketPath );

        File.Delete( SocketPath );
        Assert.False( display!.HasEnded );
        Assert.False( display.IsLost );

        using var second = Listen( );
        Assert.False( display.HasEnded );
    }

    /// <summary>The daemon's own old connection, or another client's, has the same path in the kernel's list.</summary>
    [Fact]
    public void AnOpenConnectionDoesNotKeepAClosedCompositorAlive( )
    {
        var listener = Listen( );
        var display = Remember( SocketPath );
        using var client = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        client.Connect( new UnixDomainSocketEndPoint( SocketPath ) );
        using var accepted = listener.Accept( );

        Assert.False( display!.HasEnded );

        listener.Dispose( );
        Assert.True( WaitUntilEnded( display! ) );
    }

    [Fact]
    public void ADisplayThatCannotBeFoundIsNotRemembered( )
    {
        Assert.Null( Remember( SocketPath ) );
        Assert.Null( Remember( null ) );

        using var listener = Listen( );
        Assert.Null( DisplaySocket.Remember( name => name == "WAYLAND_DISPLAY" ? Name : null ) );
        Assert.Null( DisplaySocket.Remember( name => name == "WAYLAND_SOCKET" ? "5" : SocketPath ) );
        Assert.Null( DisplaySocket.Remember( _ => SocketPath, Path.Combine( _root.FullName, "missing" ) ) );
    }

    [Fact]
    public void AListThatCannotBeReadLaterDoesNotEndTheCompositor( )
    {
        var table = Path.Combine( _root.FullName, "unix" );
        File.WriteAllText( table, $"0000000000000000: 00000002 00000000 00010000 0001 01 4711 {SocketPath}\n" );
        var display = DisplaySocket.Remember( name => name == "WAYLAND_DISPLAY" ? SocketPath : null, table );

        File.Delete( table );

        Assert.False( display!.HasEnded );
        Assert.False( display.IsLost );
    }

    private DisplaySocket? Remember( string? display ) => DisplaySocket.Remember( name => name switch
    {
        "WAYLAND_DISPLAY" => display,
        "XDG_RUNTIME_DIR" => _root.FullName,
        _ => null
    } );

    private Socket Listen( )
    {
        var listener = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        listener.Bind( new UnixDomainSocketEndPoint( SocketPath ) );
        listener.Listen( 1 );

        return listener;
    }

    // Parallel process-spawning tests can briefly inherit a SOCK_CLOEXEC descriptor between fork and exec,
    // keeping the socket in /proc/net/unix for a few milliseconds after Dispose.
    private static bool WaitUntilEnded( DisplaySocket display ) =>
        SpinWait.SpinUntil( ( ) => display.HasEnded, CloseTimeout );
}
