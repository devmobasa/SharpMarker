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

        var console = typeof( Program ).Assembly.GetName( ).Name == WindowsPreviewLayout.ConsoleApp;
        try
        {
            var folder = AppContext.BaseDirectory;
            var root = console ? Path.Combine( folder, ".." ) : folder;
            var installation = new WindowsPreviewInstallation( root );
            using var child = Process.Start( installation.ChildStartInfo( args, console ) );
            if ( child is null )
            {
                return 1;
            }

            if ( !console )
            {
                return 0;
            }

            child.WaitForExit( );

            return child.ExitCode;
        }
        catch ( Exception error ) when ( error is IOException or InvalidDataException or UnauthorizedAccessException or Win32Exception or ArgumentException )
        {
            if ( console )
            {
                Console.Error.WriteLine( error.Message );
            }
            else if ( !args.Contains( "--background", StringComparer.Ordinal ) )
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
