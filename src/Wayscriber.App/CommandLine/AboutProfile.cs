using System.Globalization;
using Wayscriber.Config;
using Wayscriber.Services;
using Wayscriber.Services.Diagnostics;

namespace Wayscriber.App;

internal static class AboutProfile
{
    internal static void Print( LaunchOptions options, AppPaths paths, string language, TextWriter output, TimeProvider time )
    {
        var daemon = DaemonProbe.Read( paths.StateDirectory, time );
        var text = CliText.For( language );
        var pid = daemon.ProcessId?.ToString( CultureInfo.InvariantCulture );
        pid ??= text.Captions[daemon.Running ? CliCaption.PidUnavailable : CliCaption.PidStopped];

        output.WriteLine( text.Format( CliCaption.ConfigPath, paths.Config ) );
        output.WriteLine( text.Format( CliCaption.StatePath, paths.StateDirectory ) );
        output.WriteLine( text.Format( CliCaption.LogPath, options.ResolveLogPath( paths ) ) );
        output.WriteLine( text.Format( CliCaption.SocketPath, DaemonInstance.ActivationPath( paths.StateDirectory ) ) );
        output.WriteLine( text.Format( CliCaption.DaemonPid, pid ) );
    }
}
