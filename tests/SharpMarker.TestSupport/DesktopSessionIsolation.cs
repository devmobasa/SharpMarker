using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SharpMarker.TestSupport;

/// <summary>Compiled into every test assembly so isolation precedes test discovery, even without a TestSupport call.</summary>
internal static class DesktopSessionIsolation
{
    internal const string DeadAddress = "unix:path=/nonexistent/wayscriber-test-session-bus";

    private const string MissingRuntimeDirectory = "/nonexistent/wayscriber-test-runtime";

    private const string MissingWaylandDisplay = "/nonexistent/wayscriber-test-wayland";

    [ModuleInitializer]
    internal static void Initialize( )
    {
        Isolate( "DBUS_SESSION_BUS_ADDRESS", DeadAddress );
        Isolate( "XDG_RUNTIME_DIR", MissingRuntimeDirectory );
        Isolate( "WAYLAND_DISPLAY", MissingWaylandDisplay );
        Isolate( "WAYLAND_SOCKET", null );
        Isolate( "DISPLAY", null );
        Isolate( "HYPRLAND_INSTANCE_SIGNATURE", null );
        Isolate( "SWAYSOCK", null );
    }

    private static void Isolate( string name, string? value )
    {
        Environment.SetEnvironmentVariable( name, value );
        if ( !OperatingSystem.IsLinux( ) )
        {
            return;
        }

        var result = value is null ? unsetenv( name ) : setenv( name, value, 1 );
        if ( result != 0 )
        {
            throw new InvalidOperationException( "Could not isolate the test desktop environment." );
        }
    }

    [DllImport( "libc", CharSet = CharSet.Ansi, ExactSpelling = true )]
    private static extern int setenv( string name, string value, int overwrite );

    [DllImport( "libc", CharSet = CharSet.Ansi, ExactSpelling = true )]
    private static extern int unsetenv( string name );
}
