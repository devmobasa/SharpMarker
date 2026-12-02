using System.Net.Sockets;
using System.Text.Json.Nodes;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class ProfileMonitorTests
{
    [Fact]
    [Trait( "Category", "Linux" )]
    public void RuntimeLeavesRoomForHyprlandsInstanceSignatureAndBothSocketNames( )
    {
        using var profile = new IsolatedProfile( new Dictionary<string, string>( ) );
        var path = Path.Combine( profile.Environment["XDG_RUNTIME_DIR"], "hypr", new string( 'a', 64 ), ".socket2.sock" );
        Assert.True( System.Text.Encoding.UTF8.GetByteCount( path ) < 108, path );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void PrivateProfileDropsHostDisplayAndBusAndUsesSevenOwnerOnlyDirectories( )
    {
        var inherited = new Dictionary<string, string>
        {
            ["PATH"] = "/usr/bin:/bin",
            ["USER"] = "fixture",
            ["HOME"] = "/host",
            ["WAYLAND_DISPLAY"] = "host",
            ["DISPLAY"] = ":1",
            ["DBUS_SESSION_BUS_ADDRESS"] = "unix:path=/host/bus",
            ["XAUTHORITY"] = "/host/auth"
        };

        string root;
        using ( var profile = new IsolatedProfile( inherited ) )
        {
            root = profile.Root;
            foreach ( var key in Confinement.Writable )
            {
                Assert.StartsWith( root + "/", profile.Environment[key] );
                Assert.Equal( 0x1c0, LinuxFiles.Read( profile.Environment[key] )
                                         .Mode &
                                     0x1ff );
            }

            Assert.Equal( "/usr/bin:/bin", profile.Environment["PATH"] );
            Assert.False( profile.Environment.ContainsKey( "WAYLAND_DISPLAY" ) );
            Assert.False( profile.Environment.ContainsKey( "DBUS_SESSION_BUS_ADDRESS" ) );
            Assert.False( profile.Environment.ContainsKey( "DISPLAY" ) );
            Assert.False( profile.Environment.ContainsKey( "XAUTHORITY" ) );
        }

        Assert.False( Directory.Exists( root ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task BridgeUsesShortOwnedSocketAliasesAndRejectsARegularFileOrMalformedSignature( )
    {
        using var work = new Workspace( );
        var inherited = new Dictionary<string, string>
        {
            ["PATH"] = "/usr/bin:/bin",
            ["XDG_RUNTIME_DIR"] = work.Root,
            ["HYPRLAND_INSTANCE_SIGNATURE"] = "source",
            ["WAYLAND_DISPLAY"] = "wayland-test"
        };

        var ipc = Path.Combine( work.Root, "hypr/source/.socket.sock" );
        Directory.CreateDirectory( Path.GetDirectoryName( ipc )! );
        using var wayland = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        using var commands = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        wayland.Bind( new UnixDomainSocketEndPoint( Path.Combine( work.Root, "wayland-test" ) ) );
        commands.Bind( new UnixDomainSocketEndPoint( ipc ) );
        commands.Listen( 1 );
        using var profile = new IsolatedProfile( inherited );
        profile.BridgeCompositor( inherited );
        var alias = Path.Combine( profile.Environment["XDG_RUNTIME_DIR"], "hypr", profile.Environment["HYPRLAND_INSTANCE_SIGNATURE"], ".socket.sock" );
        using var client = new Socket( AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified );
        await client.ConnectAsync( new UnixDomainSocketEndPoint( alias ), TestContext.Current.CancellationToken );
        Assert.True( LinuxFiles.Read( alias )
            .Link );

        Assert.True( alias.Length < 108 );
        using var invalid = new IsolatedProfile( inherited );
        inherited["HYPRLAND_INSTANCE_SIGNATURE"] = "../escape";
        Assert.Throws<ArgumentException>( ( ) => invalid.BridgeCompositor( inherited ) );
        inherited["HYPRLAND_INSTANCE_SIGNATURE"] = "source";
        inherited["WAYLAND_DISPLAY"] = work.Write( "regular", "" );
        Assert.Throws<ArgumentException>( ( ) => invalid.BridgeCompositor( inherited ) );
    }

    [Fact]
    public void CursorRestoreGeometryHandlesRotatedOutputsAndNegativeOrigins( )
    {
        var monitors = JsonNode.Parse( """
                                       [{"name":"left","width":1920,"height":1080,"scale":1,"x":-1080,"y":0,"transform":1},
                                        {"name":"main","width":3840,"height":2160,"scale":1.6666666666666667,"x":0,"y":0,"refreshRate":60}]
                                       """ )!.AsArray( );

        Assert.Equal( new CursorTarget( "left", 1080, 1920, 540, 400 ), MonitorGeometry.Cursor( monitors, -540, 400 ) );
        Assert.Equal( new CursorTarget( "main", 2304, 1296, 100, 200 ), MonitorGeometry.Cursor( monitors, 100, 200 ) );
        Assert.Throws<ArgumentException>( ( ) => MonitorGeometry.Cursor( monitors, -2000, -2000 ) );
        Assert.Equal( "main", MonitorGeometry
            .Validate( monitors, "main" )["name"]!.GetValue<string>( ) );

        monitors[1]!["refreshRate"] = 0;
        Assert.Throws<ArgumentException>( ( ) => MonitorGeometry.Validate( monitors, "main" ) );
        monitors[1]!["refreshRate"] = 60;
        monitors[1]!["transform"] = 1;
        Assert.Throws<ArgumentException>( ( ) => MonitorGeometry.Validate( monitors, "main" ) );
    }
}
