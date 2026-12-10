using SharpMarker.Config;
using SharpMarker.Services;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.App;

internal static class Program
{
    /// <summary>This process's monotonic start time, which a held-drawing request carries to the daemon.</summary>
    internal static long Started { get; private set; }

    public static int Main( string[] args )
    {
        // A held-drawing request is ordered by when its process started, so the time is read before anything else.
        Started = System.Diagnostics.Stopwatch.GetTimestamp( );
        LaunchOptions? options = null;
        try
        {
            if ( args.Length == 0 )
            {
                return PrintHelp( null );
            }

            options = LaunchOptions.Parse( args );

            return Run( options );
        }
        catch ( ArgumentException error ) when ( options is null )
        {
            var text = CliText.For( LaunchOptions.RequestedLanguage( args ) );
            var json = args.TakeWhile( argument => argument != TokenNames.Character002DCharacter002D ).Contains( CliOptions.Json );

            return CliOutput.Fail( json, CliErrorCode.Usage, CliOutput.WithNextStep( error.Message, text.Captions[CliCaption.UsageNext] ), CliExit.Usage );
        }
        catch ( DaemonControlRefusedException error )
        {
            var message = CliText.For( options?.Language ).ControlRefusal( error.Refusal );

            return CliOutput.Fail( options?.Json == true, CliErrorCode.Refused, message, CliExit.Failed );
        }
        catch ( Exception error ) when ( error is ArgumentException or IOException or UnauthorizedAccessException or InvalidOperationException )
        {
            if ( error is SessionRestoreException restore )
            {
                StartupFailureNotification
                    .ShowAsync( restore.NotificationTitle, error.Message, CancellationToken.None )
                    .GetAwaiter( )
                    .GetResult( );
            }

            var text = CliText.For( options?.Language );
            var next = text.Captions[FailureNextStep( options, error )];
            var exit = error is DaemonAlreadyRunningException ? CliExit.AlreadyRunning : CliExit.Failed;
            var reason = error is DaemonAlreadyRunningException { HasLaunchOverrides: false } ? text.Captions[CliCaption.ProfileInUse] : error.Message;

            return CliOutput.Fail( options?.Json == true, ErrorCode( error ), CliOutput.WithNextStep( reason, next ), exit );
        }
    }

    private static int Run( LaunchOptions options ) => options switch
    {
        { Version: true } => PrintVersion( ),
        { Help: true } => PrintHelp( options.Language ),
        { ListCommands: true } => CommandListing.Print( options, new AppPaths( ), Console.Out, TimeProvider.System ),
        { Question: not null } => AskCommand.Run( options, new AppPaths( ), Console.Out, Console.Error, TimeProvider.System ),
        { RemoteCommand: not null } => RemoteCommands.Run( options, new AppPaths( ), Console.Out, Console.Error, TimeProvider.System ),
        { Captures: true } => CapturesCommand.Run( options, new AppPaths( ), Console.Out, Console.Error ),
        { Status: true } => StatusCommand.Run( options, new AppPaths( ), Console.Out, Console.Error, TimeProvider.System ),
        { ListLanguages: true } => LanguageListing.Print( Console.Out, options.Json ),
        { About: true } => About( options ),
        { PrintBinds: { } syntax } => PrintBinds( syntax, options.CliBinds, options.Language ),
        { ImportWayscriber: true } => Import( options ),
        { Doctor: true } => DoctorCommand.Run( options, Console.Out, TimeProvider.System ),
        { CheckUpdate: true } => UpdateCheckCommand.Run( options, TimeProvider.System ),
        { Completions: { } shell } => ShellCompletions.Print( shell, Console.Out ),
        { Logs: true } => LogTail.Run( options, new AppPaths( ), Console.Out, Console.Error, TimeProvider.System ),
        { CheckConfig: true } => ConfigCheck.Run( options, new AppPaths( ), Console.Out ),
        { PrintKeymap: true } => KeymapCommand.Run( options, new AppPaths( ), Console.Out, Console.Error ),
        { PrintConfig: true } => PrintConfiguration( options ),
        { SessionAction: not null } => SessionCli.Run( options, new AppPaths( ), Console.Out ),
        { Setup: { } action } => RunSetup( action, options ),
        _ => ActiveApplication.Run( options )
    };

    private static int PrintHelp( string? language )
    {
        var text = CliText.For( language );
        Console.WriteLine( text.Captions[CliCaption.Help] );
        Console.WriteLine( text.Captions[CliCaption.HelpNext] );

        return CliExit.Done;
    }

    private static int PrintVersion( )
    {
        Console.WriteLine( $"Wayscriber {AppBuild.InformationalVersion ?? "unknown"}" );

        return CliExit.Done;
    }

    private static int About( LaunchOptions options )
    {
        var paths = new AppPaths( );
        var configured = new ConfigurationStore( paths ).Load( ).Config.Ui.Language;
        var environment = UiLanguageEnvironment.Read( Environment.GetEnvironmentVariable );
        var language = UiLanguages.Resolve( configured, environment with { Override = options.Language ?? environment.Override } );
        if ( language.Diagnostic is { } diagnostic )
        {
            Console.Error.WriteLine( diagnostic );
        }

        AboutProfile.Print( options, paths, language.Language, Console.Out, TimeProvider.System );

        var exit = AboutLauncher
            .RunAsync( CompanionBundle.Directory, Console.Error, TimeProvider.System, CancellationToken.None, language: language.Language )
            .GetAwaiter( )
            .GetResult( );

        if ( exit != CliExit.Done )
        {
            Console.Error.WriteLine( CliText.For( language.Language ).Captions[CliCaption.SeeDoctor] );
        }

        return exit;
    }

    private static int PrintBinds( string syntax, bool cliBinds, string? language )
    {
        string? commit = null;
        if ( Environment.GetEnvironmentVariable( LocalNames.HYPRLANDINSTANCESIGNATURE ) is { Length: > 0 } )
        {
            commit = HyprlandEvents
                .CompositorCommitAsync( )
                .GetAwaiter( )
                .GetResult( );
        }

        var text = ApplicationLanguages.Shipped
            .ForLaunch( language )
            .Resolve( UiLanguageNames.Automatic ).Text.Services;

        return BindPrinter.Print( syntax, cliBinds, BindPrinter.Launcher( ), commit, Console.Out, text );
    }

    private static int Import( LaunchOptions options ) =>
        WayscriberImportCommand.Run( options, new AppPaths( ), Environment.GetFolderPath( Environment.SpecialFolder.UserProfile ),
            Environment.GetEnvironmentVariable( "XDG_CONFIG_HOME" ), Environment.GetEnvironmentVariable( "XDG_DATA_HOME" ), Console.Out );

    private static int PrintConfiguration( LaunchOptions options )
    {
        var exit = ConfigurationPrinter
            .PrintAsync( new AppPaths( ), options.Config, Console.Out, Console.Error )
            .GetAwaiter( )
            .GetResult( );

        if ( exit != CliExit.Done )
        {
            Console.Error.WriteLine( CliText.For( options.Language ).Captions[CliCaption.CheckConfiguration] );
        }

        return exit;
    }

    private static int RunSetup( SetupAction action, LaunchOptions options )
    {
        var setup = new IntegrationSetup( new AppPaths( ), AppContext.BaseDirectory );
        var result = setup
            .RunAsync( action, !options.NoEnable )
            .GetAwaiter( )
            .GetResult( );

        ServiceListing.Print( result, options.Json, Console.Out );

        return CliExit.Done;
    }

    private static string ErrorCode( Exception error ) => error switch
    {
        UnauthorizedAccessException => CliErrorCode.Permission,
        SetupException { Issue.Kind: SetupFailureKind.ProcessFailed } => CliErrorCode.Unavailable,
        SetupException => CliErrorCode.Refused,
        InvalidOperationException { InnerException: OperationCanceledException } or IOException => CliErrorCode.Unavailable,
        _ => CliErrorCode.Refused
    };

    private static CliCaption FailureNextStep( LaunchOptions? options, Exception error )
    {
        if ( error is DaemonAlreadyRunningException )
        {
            return CliCaption.ReleaseProfileBeforeRetry;
        }

        if ( options?.Control is not null )
        {
            return CliCaption.StopBeforeRetry;
        }

        if ( options?.Setup is not null )
        {
            return CliCaption.SetupNext;
        }

        if ( options?.SessionAction is not null )
        {
            return CliCaption.SessionNext;
        }

        return CliCaption.SeeDoctor;
    }
}

file static class LocalNames
{
    internal const string HYPRLANDINSTANCESIGNATURE = "HYPRLAND_INSTANCE_SIGNATURE";
}
