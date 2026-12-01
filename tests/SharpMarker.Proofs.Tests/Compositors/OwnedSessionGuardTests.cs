using SharpMarker.Proofs.Compositors;
using SharpMarker.Tooling;

namespace SharpMarker.Proofs.Tests;

[Trait( "Category", "Linux" )]
public sealed class OwnedSessionGuardTests
{
    [Theory]
    [InlineData( "WAYLAND_DISPLAY", "/run/user/1000/wayland-0" )]
    [InlineData( "XDG_RUNTIME_DIR", "/run/user/1000" )]
    [InlineData( "DBUS_SESSION_BUS_ADDRESS", "unix:path=/run/user/1000/bus" )]
    [InlineData( "HYPRLAND_INSTANCE_SIGNATURE", "owner-session" )]
    [InlineData( "DISPLAY", ":0" )]
    [InlineData( "SWAYSOCK", "/run/user/1000/sway-ipc.sock" )]
    [InlineData( "XDG_CONFIG_HOME", "/home/user/.config" )]
    [InlineData( "XDG_DATA_HOME", "/home/user/.local/share" )]
    [InlineData( "XDG_STATE_HOME", "/home/user/.local/state" )]
    [InlineData( "XDG_CACHE_HOME", "/home/user/.cache" )]
    public void DesktopEndpointsAreRefusedBeforeStartingAClient( string key, string value )
    {
        using var profile = new IsolatedProfile( new Dictionary<string, string>( ) );
        OwnedSessionGuard.RequirePrivate( profile.Root, profile.Environment );
        profile.Environment[key] = value;

        Assert.Throws<ProofFailure>( ( ) => OwnedSessionGuard.RequirePrivate( profile.Root, profile.Environment ) );
    }

    [Fact]
    public void APrivateLookingSymlinkToTheDesktopIsRefused( )
    {
        using var profile = new IsolatedProfile( new Dictionary<string, string>( ) );
        var alias = Path.Combine( profile.Environment["XDG_RUNTIME_DIR"], "owner" );
        Directory.CreateSymbolicLink( alias, "/run" );
        profile.Environment["WAYLAND_DISPLAY"] = Path.Combine( alias, "wayland-0" );

        Assert.Throws<ProofFailure>( ( ) => OwnedSessionGuard.RequirePrivate( profile.Root, profile.Environment ) );
    }

    [Fact]
    public void APrivateBusWithADesktopFallbackIsRefused( )
    {
        using var profile = new IsolatedProfile( new Dictionary<string, string>( ) );
        profile.Environment["DBUS_SESSION_BUS_ADDRESS"] = "unix:path=" + Path.Combine( profile.Environment["XDG_RUNTIME_DIR"], "bus" ) +
                                                       ";unix:path=/run/user/1000/bus";

        Assert.Throws<ProofFailure>( ( ) => OwnedSessionGuard.RequirePrivate( profile.Root, profile.Environment ) );
    }
}
