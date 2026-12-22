namespace SharpMarker.Config;

/// <summary>The release installer and interactive setup use the same application identity and launch commands.</summary>
public static class IntegrationFiles
{
    public static string DesktopEntry( string launcher )
    {
        Validate( launcher );
        var escaped = launcher
            .Replace( "\\", "\\\\\\\\", StringComparison.Ordinal )
            .Replace( "\"", "\\\\\"", StringComparison.Ordinal )
            .Replace( "$", "\\\\$", StringComparison.Ordinal )
            .Replace( "`", "\\\\`", StringComparison.Ordinal )
            .Replace( "%", "%%", StringComparison.Ordinal );

        return "[Desktop Entry]\nType=Application\nName=Wayscriber\nComment=Draw and annotate on Wayland\n" +
               "GenericName=Screen Annotation\nKeywords=draw;annotate;screenshot;whiteboard;wayland;\n" +
               "Comment[zh_CN]=在 Wayland 桌面上绘图和标注\nGenericName[zh_CN]=屏幕标注\n" +
               "Keywords[zh_CN]=绘图;标注;截图;白板;draw;annotate;screenshot;whiteboard;wayland;\n" +
               $"Exec=\"{escaped}\" --active\nTerminal=false\nCategories=Graphics;Utility;\nStartupNotify=false\n";
    }

    public static string Service( string launcher )
    {
        Validate( launcher );
        var escaped = launcher
            .Replace( "\\", "\\\\", StringComparison.Ordinal )
            .Replace( "\"", "\\\"", StringComparison.Ordinal )
            .Replace( "%", "%%", StringComparison.Ordinal );

        // 4 and 75 are the exit codes of a stop with problems and of a profile another instance owns.
        return "[Unit]\nDescription=Wayscriber daemon\nAfter=graphical-session.target\nPartOf=graphical-session.target\n\n" +
               "[Service]\nType=simple\n" +
               "ExecStartPre=/bin/sh -c 'case \"$${WAYLAND_DISPLAY}\" in /*) socket=\"$${WAYLAND_DISPLAY}\";; " +
               "*) socket=\"$${XDG_RUNTIME_DIR}/$${WAYLAND_DISPLAY}\";; esac; " +
               "for attempt in 1 2 3 4 5 6 7 8 9 10; do [ -n \"$${WAYLAND_DISPLAY}\" ] && [ -S \"$$socket\" ] && exit 0; sleep 1; done; exit 1'\n" +
               $"ExecStart=\"{escaped}\" --daemon\n" +
               "Restart=on-failure\nRestartSec=5\nRestartPreventExitStatus=4 75\nSuccessExitStatus=75\nTimeoutStopSec=40\n\n" +
               "[Install]\nWantedBy=graphical-session.target\n";
    }

    private static void Validate( string launcher )
    {
        if ( !Path.IsPathFullyQualified( launcher ) || launcher.Any( char.IsControl ) )
        {
            throw new ArgumentException( "Launcher must be an absolute path without control characters.", nameof( launcher ) );
        }
    }
}
