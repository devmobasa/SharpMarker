using SharpMarker.Tooling;

namespace SharpMarker.Proofs.Compositors;

/// <summary>Refuses desktop endpoints or application folders outside the harness before a client starts.</summary>
internal static class OwnedSessionGuard
{
    internal static void RequirePrivate( string root, IReadOnlyDictionary<string, string> environment )
    {
        foreach ( var key in Confinement.Writable )
        {
            RequirePath( root, environment.GetValueOrDefault( key, "" ), key );
        }

        var runtime = environment["XDG_RUNTIME_DIR"];
        var display = environment.GetValueOrDefault( "WAYLAND_DISPLAY", "" );
        if ( display.Length > 0 )
        {
            RequirePath( root, Path.GetFullPath( display, runtime ), "WAYLAND_DISPLAY" );
        }

        var bus = environment.GetValueOrDefault( "DBUS_SESSION_BUS_ADDRESS", "" );
        if ( bus.Length > 0 )
        {
            const string prefix = "unix:path=";
            Proof.Require( bus.StartsWith( prefix, StringComparison.Ordinal ) && !bus.Contains( ';' ) && !bus.Contains( ',' ),
                "Only a single private path-based bus is allowed." );
            RequirePath( root, bus[prefix.Length..], "DBUS_SESSION_BUS_ADDRESS" );
        }

        var sway = environment.GetValueOrDefault( "SWAYSOCK", "" );
        if ( sway.Length > 0 )
        {
            RequirePath( root, sway, "SWAYSOCK" );
        }

        var signature = environment.GetValueOrDefault( "HYPRLAND_INSTANCE_SIGNATURE", "" );
        if ( signature.Length > 0 )
        {
            Proof.Require( Path.GetFileName( signature ) == signature && Directory.Exists( Path.Combine( runtime, "hypr", signature ) ),
                "The Hyprland signature must belong to the private runtime." );
            RequirePath( root, Path.Combine( runtime, "hypr", signature ), "HYPRLAND_INSTANCE_SIGNATURE" );
        }

        Proof.Require( string.IsNullOrEmpty( environment.GetValueOrDefault( "DISPLAY" ) ), "A container proof must not inherit an X11 display." );
    }

    private static void RequirePath( string root, string path, string key )
    {
        Proof.Require( Path.IsPathFullyQualified( path ) &&
                       LinuxFiles.Resolve( path ).StartsWith( LinuxFiles.Resolve( root ) + Path.DirectorySeparatorChar, StringComparison.Ordinal ),
            key + " must stay inside the private harness." );
    }
}
