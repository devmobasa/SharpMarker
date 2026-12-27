using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Wayscriber.AvaloniaHost;
using Wayscriber.Config;
using Wayscriber.Diagnostics;

namespace Wayscriber.App.Mac;

internal static class Program
{
    internal const string BackgroundOption = PreviewPermissionHelper.BackgroundOption;

    internal const string SoftwareOption = MacPreviewProtocol.SoftwareOption;

    internal const string WindowedOption = "--windowed";

    [STAThread]
    private static int Main( string[] args )
    {
        if ( PreviewBuild.TryWriteVersion( args, Console.Out ) )
        {
            return 0;
        }

        if ( args is ["--help"] )
        {
            Console.WriteLine(
                $"{BuildInfo.ProductName} [--background] [--software] [--windowed] | {PreviewBuild.VersionOption} | {PreviewBuild.ShortVersionOption}" );
            Console.WriteLine( "Apple Silicon, macOS 26+. US-layout keys; save drawings before quitting." );

            return 0;
        }

        PreviewSmokeOptions? smoke = null;
        try
        {
            if ( args.Contains( MacSmokeProtocol.Option ) )
            {
                smoke = PreviewSmokeOptions.Parse( args, Environment.GetEnvironmentVariable( "HOME" ) ?? "" );
            }
            else if ( args.Contains( MacPreviewProtocol.LaunchCheckOption ) )
            {
                PreviewLaunchCheckOptions.Validate( args, Environment.GetEnvironmentVariable( "HOME" ) ?? "",
                    Environment.GetFolderPath( Environment.SpecialFolder.UserProfile ) );
            }
            else if ( !args.All( IsKnownOption ) )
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

        var background = args.Contains( BackgroundOption );
        var software = args.Contains( SoftwareOption );
        var startupProbe = smoke is not null || args.Contains( MacPreviewProtocol.StartupProbeOption );
        var resume = PreviewPermissionHelper.ResumeOverlay( args );
        var modes = software ? new[] { AvaloniaNativeRenderingMode.Software } :
            new[] { AvaloniaNativeRenderingMode.Metal, AvaloniaNativeRenderingMode.OpenGl, AvaloniaNativeRenderingMode.Software };
        Console.WriteLine( PreviewBuild.Identity );
        Console.WriteLine( "Requested rendering order: " + string.Join( ", ", modes ) );
        Console.WriteLine( "Keyboard: US-layout drawing shortcuts; native committed text and composition; Command text-editing shortcuts." );
        Console.WriteLine( $"Render clock: managed {ManagedRenderServices.FramesPerSecond} Hz; CoreVideo registration is not required." );
        AvaloniaLocator.Current = new ManagedRenderServices( AvaloniaLocator.Current );
        try
        {
            return AppBuilder
                .Configure<Application>( ( ) => new PreviewApplication( args.Contains( WindowedOption ), startupProbe, smoke, resume,
                    args.Contains( MacPreviewProtocol.LaunchCheckOption ), background ) )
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

    /// <summary>The options a launch accepts besides the smoke check's and the launch check's own.</summary>
    internal static bool IsKnownOption( string arg ) => arg is BackgroundOption or SoftwareOption or WindowedOption or
        MacPreviewProtocol.StartupProbeOption or PreviewPermissionHelper.ResumeDrawingOption or PreviewPermissionHelper.ResumePassThroughOption;

    internal const int MinimumMacVersion = 26;
}
