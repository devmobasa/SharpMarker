using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.DesktopPreview;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.WindowsProof;

internal static class Program
{
    [STAThread]
    private static int Main( string[] args )
    {
        if ( PreviewBuild.TryWriteVersion( args, Console.Out ) )
        {
            return 0;
        }

        var profile = Path.Combine( Environment.GetFolderPath( Environment.SpecialFolder.LocalApplicationData ), WindowsProfileNames.Folder );
        var parsed = ProofOptions.Parse( args, profile );
        if ( parsed.Options is not { } options )
        {
            Console.Error.WriteLine( parsed.Error );

            return UsageExitCode;
        }

        if ( options.Help )
        {
            Console.WriteLine( ProofOptions.Usage );

            return 0;
        }

        if ( !OperatingSystem.IsWindowsVersionAtLeast( 10, 0, 19041 ) )
        {
            Console.Error.WriteLine( $"{BuildInfo.ProductName} runs on Windows 11." );

            return UsageExitCode;
        }

        return Run( options );
    }

    [SupportedOSPlatform( "windows10.0.19041" )]
    private static int Run( ProofOptions options )
    {
        try
        {
            using var profile = OpenProfile( options.ProfileDirectory );
            if ( profile is null && !options.StartsWithControls )
            {
                return FailureExitCode;
            }

            using var instance = profile is null ? null : WindowsPreviewInstance
                .JoinAsync( PreviewInstanceScope.ForProfile( options.ProfileDirectory ), options.Activation ).GetAwaiter( ).GetResult( );
            if ( profile is not null && instance is null )
            {
                return 0;
            }

            return RunOwner( options, profile is not null, instance );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( error );
            Console.Error.WriteLine( "If the GPU backend failed, relaunch with --software and record the failure separately." );

            return FailureExitCode;
        }
    }

    [SupportedOSPlatform( "windows10.0.19041" )]
    private static int RunOwner( ProofOptions options, bool profileAvailable, WindowsPreviewInstance? instance )
    {
        using var log = profileAvailable
            ? new WindowsRunLog( AppPaths.ForProfile( options.ProfileDirectory ), WindowsLogHost.Preview, TimeProvider.System )
            : null;
        try
        {
            var platform = PlatformOptions( options );
            Console.WriteLine( Identity );
            log?.Record( LogLevel.Information, "preview.start", Identity );
            WritePlatformRequest( Console.Out, options, platform );
            var exit = AppBuilder
                .Configure<Application>( ( ) => new ProofApplication( options, profileAvailable, instance, log ) )
                .UsePlatformDetect( )
                .With( platform )
                .StartWithClassicDesktopLifetime( [], Avalonia.Controls.ShutdownMode.OnExplicitShutdown );
            log?.Record( LogLevel.Information, "preview.exit", exit.ToString( System.Globalization.CultureInfo.InvariantCulture ) );

            return exit;
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            log?.Record( LogLevel.Error, "preview.startup-fault", error.GetType( ).Name );
            throw;
        }
    }

    private static IDisposable? OpenProfile( string directory )
    {
        try
        {
            return NativeFiles.PinWindowsProfile( directory );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            Console.Error.WriteLine( $"Windows settings profile unavailable: {error.Message}" );

            return null;
        }
    }

    internal static void WritePlatformRequest( TextWriter output, ProofOptions options, Win32PlatformOptions platform )
    {
        var swapChain = options.Composition == ProofComposition.SwapChain;
        var composition = swapChain ? "DirectComposition (composition swap chain)" : string.Join( ", ", platform.CompositionMode );
        output.WriteLine( "Requested rendering: " + string.Join( ", ", platform.RenderingMode ) );
        output.WriteLine( "Requested composition: " + composition );
        if ( swapChain && options.Software )
        {
            output.WriteLine( ProofCompositionText.Bilingual( ProofCompositionTextKey.SwapChainSoftware ) );
        }

        output.WriteLine( "Passthrough: " + options.Passthrough );
    }

    internal static Win32PlatformOptions PlatformOptions( ProofOptions options )
    {
        var platform = new Win32PlatformOptions( );
        if ( options.Software )
        {
            platform.RenderingMode = [Win32RenderingMode.Software];
        }
        else if ( options.Composition == ProofComposition.SwapChain )
        {
            // Avalonia stops before composition registration when it falls back to software.
            platform.RenderingMode = [Win32RenderingMode.AngleEgl];
            platform.UseCompositionSwapChain = true;
        }

        if ( Composition( options ) is { } composition )
        {
            platform.CompositionMode = [composition];
        }

        return platform;
    }

    private static Win32CompositionMode? Composition( ProofOptions options ) => options.Composition switch
    {
        ProofComposition.WinUI => Win32CompositionMode.WinUIComposition,
        ProofComposition.SwapChain when options.Software => Win32CompositionMode.RedirectionSurface,
        ProofComposition.DirectComposition or ProofComposition.SwapChain => Win32CompositionMode.DirectComposition,
        ProofComposition.Redirection => Win32CompositionMode.RedirectionSurface,
        _ => null
    };

    internal static string Identity
    {
        get
        {
            var version = typeof( Program ).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>( )?.InformationalVersion;
            var os = RuntimeInformation.OSDescription;
            var architecture = RuntimeInformation.ProcessArchitecture;
            var runtime = RuntimeInformation.FrameworkDescription;

            return $"{BuildInfo.ProductName} {version} | {os} | {architecture} | {runtime}";
        }
    }

    private const int UsageExitCode = 2;

    private const int FailureExitCode = 1;
}
