using System.Reflection;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using SharpMarker.AvaloniaHost;
using SharpMarker.Config;
using SharpMarker.Diagnostics;

namespace SharpMarker.DesktopPreview;

internal static class Program
{
    internal const string SoftwareOption = MacPreviewProtocol.SoftwareOption;

    internal const string WindowedOption = "--windowed";

    [STAThread]
    private static int Main( string[] args )
    {
        if ( args is ["--help"] )
        {
            Console.WriteLine( $"{BuildInfo.ProductName} [--software] [--windowed]\nApple Silicon, macOS 26+. US-layout keys; save drawings before quitting." );

            return 0;
        }

        PreviewSmokeOptions? smoke = null;
        try
        {
            if ( args.Contains( MacSmokeProtocol.Option ) )
            {
                smoke = PreviewSmokeOptions.Parse( args, Environment.GetEnvironmentVariable( "HOME" ) ?? "" );
            }
            else if ( args.Any( arg => arg is not (SoftwareOption or WindowedOption or MacPreviewProtocol.StartupProbeOption) ) )
            {
                throw new ArgumentException( "Unknown option. Use --help." );
            }
        }
        catch ( ArgumentException error )
        {
            Console.Error.WriteLine( error.Message );

            return 2;
        }

        if ( !OperatingSystem.IsMacOSVersionAtLeast( MinimumMacVersion ) || RuntimeInformation.ProcessArchitecture != Architecture.Arm64 )
        {
            Console.Error.WriteLine( $"{BuildInfo.ProductName} requires Apple Silicon and macOS 26 or later." );

            return 2;
        }

        var software = args.Contains( SoftwareOption );
        var startupProbe = smoke is not null || args.Contains( MacPreviewProtocol.StartupProbeOption );
        var modes = software ? new[] { AvaloniaNativeRenderingMode.Software } :
            new[] { AvaloniaNativeRenderingMode.Metal, AvaloniaNativeRenderingMode.OpenGl, AvaloniaNativeRenderingMode.Software };
        Console.WriteLine( Identity );
        Console.WriteLine( "Requested rendering order: " + string.Join( ", ", modes ) );
        Console.WriteLine( "Keyboard: US-layout drawing shortcuts; native committed text and composition; Command text-editing shortcuts." );
        Console.WriteLine( $"Render clock: managed {ManagedRenderServices.FramesPerSecond} Hz; CoreVideo registration is not required." );
        AvaloniaLocator.Current = new ManagedRenderServices( AvaloniaLocator.Current );
        try
        {
            return AppBuilder
                .Configure<Application>( ( ) => new PreviewApplication( args.Contains( WindowedOption ), startupProbe, smoke ) )
                .UsePlatformDetect( )
                .With( new AvaloniaNativePlatformOptions { RenderingMode = modes } )
                .With( new MacOSPlatformOptions { ShowInDock = !startupProbe } )
                .StartWithClassicDesktopLifetime( [], ShutdownMode.OnExplicitShutdown );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( error );
            Console.Error.WriteLine( "If the GPU backend failed, relaunch with --software and record the failure separately." );

            return 1;
        }
    }

    /// <summary>The app's name in its window titles, tray menu and build identity, on Windows and macOS alike.</summary>
    internal static string AppName => BuildInfo.ProductName;

    /// <summary>How a notice names this build when it says what the build cannot do, as in "unavailable in Wayscriber for macOS".</summary>
    internal static string BuildName => OperatingSystem.IsWindows( ) ? $"{BuildInfo.ProductName} for Windows" : $"{BuildInfo.ProductName} for macOS";

    internal static string Identity =>
        $"{AppName} {typeof( Program ).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>( )?.InformationalVersion} | " +
        $"{RuntimeInformation.OSDescription} | {RuntimeInformation.ProcessArchitecture} | {RuntimeInformation.FrameworkDescription}";

    internal const int MinimumMacVersion = 26;
}
