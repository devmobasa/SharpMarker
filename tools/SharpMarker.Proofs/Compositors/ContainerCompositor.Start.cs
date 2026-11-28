using System.Globalization;

namespace SharpMarker.Proofs.Compositors;

internal sealed partial class ContainerCompositor
{
    private const string SwayConfiguration = "sway.conf";

    private const string BusLauncher = "private-dbus";

    private const string BusAddressFile = "bus-address";

    private async Task PrepareFiles( CancellationToken cancellation )
    {
        var config = Path.Combine( Root, SwayConfiguration );
        await File
            .WriteAllTextAsync( config, "xwayland disable\nseat seat0 fallback true\n", cancellation )
            .ConfigureAwait( false );

        var daemon = Path.Combine( Root, BusLauncher );
        await File.WriteAllTextAsync( daemon, "#!/bin/sh\nexec dbus-daemon --address=\"unix:path=$XDG_RUNTIME_DIR/bus\" \"$@\"\n", cancellation )
            .ConfigureAwait( false );

        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( daemon, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    private List<string> ContainerCommand( int width, int height )
    {
        List<string> command =
        [
            "run", "--detach", "--name", _container, "--userns=keep-id", "--network=none", "--cap-drop=all", "--security-opt=no-new-privileges",
            "--log-driver=k8s-file", "--volume", Root + ":" + Root + ":rw"
        ];

        foreach ( var key in new[] { "HOME", "XDG_RUNTIME_DIR", "XDG_CONFIG_HOME", "XDG_DATA_HOME", "XDG_STATE_HOME", "XDG_CACHE_HOME" } )
        {
            command.AddRange( ["--env", key + "=" + Environment[key]] );
        }

        command.AddRange( [
            "--env", "QT_QPA_PLATFORM=offscreen", "--env", "QT_FORCE_STDERR_LOGGING=1", "--env", "LIBGL_ALWAYS_SOFTWARE=1",
            "--env", "WLR_BACKENDS=headless", "--env", "WLR_RENDERER=pixman", "--env", "WLR_LIBINPUT_NO_DEVICES=1",
            "--env", "WLR_HEADLESS_OUTPUTS=1", "--env", "KWIN_COMPOSE=Q", "--env", "KWIN_WAYLAND_NO_PERMISSION_CHECKS=1",
            "--env", "KWIN_SCREENSHOT_NO_PERMISSION_CHECKS=1", _image,
            "dbus-run-session", "--dbus-daemon=" + Path.Combine( Root, BusLauncher ), "--", "/bin/sh", "-c",
            "printf '%s' \"$DBUS_SESSION_BUS_ADDRESS\" > \"$XDG_RUNTIME_DIR/" + BusAddressFile + "\"; exec \"$@\"", "owned-compositor"
        ] );

        if ( _kind == Sway )
        {
            command.AddRange( ["sway", "--unsupported-gpu", "--debug", "--config", Path.Combine( Root, SwayConfiguration )] );
        }
        else
        {
            command.AddRange( ["kwin_wayland", "--virtual", "--no-lockscreen", "--socket", "wayland-0", "--output-count", "2",
                "--width", width.ToString( CultureInfo.InvariantCulture ), "--height", height.ToString( CultureInfo.InvariantCulture )] );
        }

        return command;
    }
}
