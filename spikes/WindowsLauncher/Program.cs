using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using SharpMarker.Config;

namespace SharpMarker.WindowsLauncher;

internal static partial class Program
{
    [STAThread]
    private static int Main( string[] args )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            return 2;
        }

        try
        {
            var installation = new WindowsPreviewInstallation( AppContext.BaseDirectory );
            using var child = Process.Start( installation.ChildStartInfo( args ) );

            return child is null ? 1 : 0;
        }
        catch ( Exception error ) when ( error is IOException or InvalidDataException or UnauthorizedAccessException or Win32Exception or ArgumentException )
        {
            if ( !args.Contains( "--background", StringComparer.Ordinal ) )
            {
                _ = ShowLaunchError( 0, error.Message, BuildInfo.ProductName, ErrorIcon );
            }

            return 1;
        }
    }

    private const uint ErrorIcon = 0x10;

    [LibraryImport( "user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16 )]
    private static partial int ShowLaunchError( nint owner, string text, string title, uint flags );
}
