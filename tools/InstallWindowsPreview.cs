#:project ../src/SharpMarker.WindowsLauncher/SharpMarker.WindowsLauncher.csproj
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using SharpMarker.Config;
using SharpMarker.WindowsLauncher;

if ( args is ["--help"] or [] )
{
    Console.WriteLine( "Install or upgrade: dotnet run --file tools/InstallWindowsPreview.cs -- install BUNDLE [--root DIRECTORY]" );
    Console.WriteLine( "Rollback: dotnet run --file tools/InstallWindowsPreview.cs -- rollback [--root DIRECTORY]" );
    Console.WriteLine( "Active bundle: dotnet run --file tools/InstallWindowsPreview.cs -- active [--root DIRECTORY]" );
    Console.WriteLine( "Sign-in shortcut: dotnet run --file tools/InstallWindowsPreview.cs -- startup status|enable|disable [--root DIRECTORY]" );

    return args.Length == 0 ? 2 : 0;
}

if ( !OperatingSystem.IsWindows( ) )
{
    Console.Error.WriteLine( $"{BuildInfo.ProductName} installs per user on Windows." );

    return 2;
}

try
{
    var options = WindowsInstallOptions.Parse( args );
    var installation = new WindowsPreviewInstallation( options.Root ?? WindowsPreviewInstallation.DefaultRoot );
    if ( options.Command is ["startup", var action] )
    {
        return Startup( WindowsPreviewStartup.ForCurrentUser( installation ), action );
    }

    var bundle = options.Command switch
    {
        ["install", var source] => installation.Install( source ),
        ["rollback"] => installation.Rollback( ),
        ["active"] => installation.ActiveBundle( ),
        _ => throw new ArgumentException( "Use install BUNDLE, rollback, active, or startup. Run with --help for syntax." )
    };

    Console.WriteLine( bundle );
    Console.WriteLine( $"Launcher {installation.Launcher}" );

    return 0;
}
catch ( Exception error ) when ( error is IOException or InvalidDataException or UnauthorizedAccessException or BadImageFormatException or
                                 ArgumentException or COMException )
{
    Console.Error.WriteLine( error.Message );

    return 1;
}

[SupportedOSPlatform( "windows" )]
static int Startup( WindowsPreviewStartup startup, string action )
{
    var registration = action switch
    {
        "status" => startup.Status( ),
        "enable" => startup.Enable( ),
        "disable" => startup.Disable( ),
        _ => throw new ArgumentException( "Use startup status, startup enable, or startup disable." )
    };

    Console.WriteLine( Describe( registration ) );

    return Failed( registration, action == "enable" ) ? 1 : 0;
}

static bool Failed( WindowsStartupRegistration registration, bool enabling ) => registration switch
{
    WindowsStartupRegistration.Collision or WindowsStartupRegistration.MissingLauncher or WindowsStartupRegistration.BrokenInstallation => true,
    WindowsStartupRegistration.RemovalPending => enabling,
    _ => false
};

static string Describe( WindowsStartupRegistration registration ) => registration switch
{
    WindowsStartupRegistration.Absent => $"The {BuildInfo.ProductName} Startup shortcut is absent.",
    WindowsStartupRegistration.Collision => $"A different Windows Startup entry already uses the {BuildInfo.ProductName} shortcut name.",
    WindowsStartupRegistration.MissingLauncher => $"The {BuildInfo.ProductName} Startup shortcut is registered and its launcher is missing.",
    WindowsStartupRegistration.BrokenInstallation =>
        $"The {BuildInfo.ProductName} Startup shortcut is registered and its launcher or active bundle is invalid.",
    WindowsStartupRegistration.RemovalPending => "Windows is holding the removed shortcut name until open readers close it.",
    _ => $"The {BuildInfo.ProductName} Startup shortcut is registered. Check Startup apps in Task Manager for Windows' enabled state."
};
