using System.Reflection;
using System.Runtime.InteropServices;
using SharpMarker.Config;

namespace SharpMarker.DesktopPreview;

/// <summary>How the desktop app names itself and its build, the same on macOS and Windows, apart from either entry point.</summary>
internal static class PreviewBuild
{
    internal const string VersionOption = CommandLineNames.Version;

    internal const string ShortVersionOption = CommandLineNames.VersionShort;

    /// <summary>The app's name in its window titles, tray menu and build identity.</summary>
    internal static string AppName => BuildInfo.ProductName;

    /// <summary>How a notice names this build when it says what the build cannot do, as in "unavailable in Wayscriber for macOS".</summary>
    internal static string BuildName => OperatingSystem.IsWindows( ) ? $"{BuildInfo.ProductName} for Windows" : $"{BuildInfo.ProductName} for macOS";

    /// <summary>The version the build carries, as About and the build identity show it; null when the build recorded none.</summary>
    internal static string? Version => typeof( PreviewBuild ).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>( )?.InformationalVersion;

    internal static string Identity =>
        $"{AppName} {Version} | {RuntimeInformation.OSDescription} | {RuntimeInformation.ProcessArchitecture} | {RuntimeInformation.FrameworkDescription}";

    internal static bool TryWriteVersion( string[] args, TextWriter output )
    {
        if ( args is not ([VersionOption] or [ShortVersionOption]) )
        {
            return false;
        }

        output.WriteLine( BuildInfo.Parse( Version ).Version );

        return true;
    }
}
