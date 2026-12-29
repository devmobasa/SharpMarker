using Avalonia.Controls;
using Wayscriber.Config;
using Wayscriber.Config.Storage;
using Wayscriber.Services.Diagnostics;

namespace Wayscriber.Configurator;

internal static class Program
{
    private const int UsageExitCode = 2;

    [STAThread]
    private static int Main( string[] args )
    {
        // Before Avalonia reads its scale settings: follow the desktop's X11 scale on zero-scaled Xwayland outputs.
        if ( OperatingSystem.IsLinux( ) )
        {
            CompanionScaling.Apply( Environment.GetEnvironmentVariable, Environment.SetEnvironmentVariable );
        }

        var launch = CompanionLaunch.Parse( args, CompanionLaunch.OwnBuild );
        if ( launch.IsMissingMacProfile( OperatingSystem.IsMacOS( ) ) )
        {
            Console.Error.WriteLine( $"On macOS, pass --profile with the complete {BuildInfo.ProductName} profile directory." );

            return UsageExitCode;
        }

        if ( OperatingSystem.IsWindows( ) && launch is CompanionLaunch.Editor or CompanionLaunch.About )
        {
            return RunWindowsProfile( launch );
        }

        switch ( launch )
        {
            case CompanionLaunch.Picker picker:
                return RunPicker( picker );
            case CompanionLaunch.PrintVersion:
                Console.WriteLine( CompanionLaunch.OwnBuild );

                return 0;
            case CompanionLaunch.Editor editor:
                return RunEditor( editor );
            case CompanionLaunch.About about:
                return RunAbout( about );
            default:
                Console.Error.WriteLine( CompanionLaunch.Usage );

                return UsageExitCode;
        }
    }

    private static int RunWindowsProfile( CompanionLaunch launch )
    {
        if ( launch.ProfileDirectory is not { } profile )
        {
            Console.Error.WriteLine( $"On Windows, pass --profile with the {BuildInfo.ProductName} profile directory." );

            return UsageExitCode;
        }

        try
        {
            using var storage = NativeFiles.PinWindowsProfile( profile );
            if ( launch is CompanionLaunch.About about )
            {
                return RunAbout( about );
            }

            var editor = ( CompanionLaunch.Editor ) launch;
            using var log = new WindowsRunLog( launch.Paths, WindowsLogHost.Configurator, TimeProvider.System, editor.ConfigPath );
            log.Record( LogLevel.Information, "configurator.start", CompanionLaunch.OwnBuild ?? "unknown" );
            var result = RunEditor( editor, log );
            log.Record( result == 0 ? LogLevel.Information : LogLevel.Error, "configurator.exit", $"code {result}" );

            return result;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            CompanionHost.Emit( new Wayscriber.Config.PngPickerMessage.Failed( error.Message ) );

            return 1;
        }
    }

    /// <summary>The file picker runs until it has reported a choice, and its owner's end always stops it.</summary>
    private static int RunPicker( CompanionLaunch.Picker picker ) =>
        CompanionHost.Start( owner => new PickerApp( owner, picker.Session, ConfiguratorLanguage.Startup( picker.Language ) ),
            ShutdownMode.OnExplicitShutdown, watchOwner: true );

    private static int RunEditor( CompanionLaunch.Editor editor, WindowsRunLog? log = null )
    {
        if ( !OperatingSystem.IsWindows( ) )
        {
            _ = SystemFontCatalog.LoadAsync( );
        }

        return CompanionHost.Start(
            owner => new EditorApplication( editor.ConfigPath, owner, editor.OwnerPipe, editor.Section, editor.Search, editor.Language,
                editor.Field, editor.Paths, log ),
            ShutdownMode.OnMainWindowClose, watchOwner: editor.OwnerPipe, monitorMessages: true );
    }

    /// <summary>The About window alone: no configuration document, settings file or session is opened.</summary>
    private static int RunAbout( CompanionLaunch.About about ) => CompanionHost.Start(
        owner => new AboutApplication( about.Build, owner, about.OwnerPipe, ConfiguratorLanguage.Startup( about.Language, paths: about.Paths ), about.Update ),
        ShutdownMode.OnMainWindowClose, watchOwner: about.OwnerPipe );
}
