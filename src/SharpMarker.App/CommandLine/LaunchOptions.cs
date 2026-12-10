using System.Collections.Frozen;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Services;
using ConfigTokens = global::SharpMarker.Config;
using InteractionTokens = global::SharpMarker.Interaction.Names;
using ServicesTokens = global::SharpMarker.Services;

namespace SharpMarker.App;

internal sealed partial record LaunchOptions( bool Active, string? Mode, string? Session, string? Config, string? LogFile, bool Verbose )
{
    // The legacy short aliases. A short option never takes an attached value.
    private static readonly FrozenDictionary<string, string> ShortAliases = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        [CliOptions.A] = CliOptions.Active,
        [CliOptions.D] = CliOptions.Daemon,
        [CliOptions.V] = CliOptions.Verbose,
        [CliOptions.VersionShort] = CliOptions.Version,
        [CliOptions.M] = CliOptions.Mode,
        [CliOptions.C] = CliOptions.Config,
        [CliOptions.H] = CliOptions.Help,
        [CliOptions.LinesShort] = CliOptions.Lines,
        [CliOptions.FollowShort] = CliOptions.Follow
    }.ToFrozenDictionary( StringComparer.Ordinal );

    private static readonly FrozenSet<string> ValueOptions = FrozenSet.Create( StringComparer.Ordinal, CliOptions.Mode, CliOptions.Session, CliOptions.Config,
        CliOptions.LogFile, CliOptions.RenameSession, CliOptions.PrintBinds, CliOptions.DaemonAction, CliOptions.Do, CliOptions.Origin, CliOptions.Language,
        CliOptions.Lines, CliOptions.Completions, CliOptions.Ask, CliOptions.Timeout );

    private static readonly FrozenSet<string> Flags = FrozenSet.Create( StringComparer.Ordinal, CliOptions.Active, CliOptions.Daemon, CliOptions.Verbose,
        CliOptions.Help, CliOptions.Version, CliOptions.PrintConfig, CliOptions.Toggle, CliOptions.Stop, CliOptions.Signal,
        CliOptions.About, CliOptions.Frozen, CliOptions.Passthrough, CliOptions.SessionInfo, CliOptions.ClearSession, CliOptions.ClearToolState,
        CliOptions.ResumeSession, CliOptions.NoResumeSession, CliOptions.ExitAfterCapture, CliOptions.NoExitAfterCapture, CliOptions.Freeze,
        CliOptions.FreezeOnShow, CliOptions.NoTray, CliOptions.DrawOn, CliOptions.DrawOff, CliOptions.DrawToggle, CliOptions.DrawStroke,
        CliOptions.InstallService, CliOptions.RemoveService, CliOptions.ServiceStatus, CliOptions.InstallDesktopEntry, CliOptions.RemoveDesktopEntry,
        CliOptions.NoEnable, CliOptions.CheckUpdate, CliOptions.Portal, CliOptions.Cli, CliOptions.LightToggle, CliOptions.LightDrawOn,
        CliOptions.LightDrawOff, CliOptions.LightDrawToggle, CliOptions.ListCommands, CliOptions.ListLanguages, CliOptions.DaemonToggle,
        CliOptions.Doctor, CliOptions.Json, CliOptions.ImportWayscriber, CliOptions.DryRun, CliOptions.Logs, CliOptions.Follow, CliOptions.CheckConfig,
        CliOptions.PrintKeymap, CliOptions.Captures, CliOptions.Status, CliOptions.Wait, CliOptions.Region, CliOptions.Window, CliOptions.Now );

    internal static IEnumerable<string> OptionNames( ) => [.. Flags, .. ValueOptions, .. ShortAliases.Keys, CliOptions.SessionFile];

    internal static bool TakesValue( string option ) => ValueOptions.Contains( Split( option ).Name );

    internal static string CanonicalName( string option ) => Split( option ).Name;

    internal bool NoTray { get; init; }

    internal DaemonControl? Control { get; init; }

    internal bool Daemon { get; init; }

    internal bool PrintConfig { get; init; }

    /// <summary><c>--frozen</c>: a <c>--toggle</c> that shows the overlay opens it frozen.</summary>
    internal bool Frozen { get; init; }

    internal bool Help { get; init; }

    /// <summary>Ask the release feed, or the recorded source checkout after a feed failure, whether a newer version exists; no overlay.</summary>
    internal bool CheckUpdate { get; init; }

    /// <summary>Open the bundled About window for this executable; no overlay, lock or user state is involved.</summary>
    internal bool About { get; init; }

    internal bool Version { get; init; }

    internal static LaunchOptions Parse( string[] args ) => Parse( args, Environment.GetFolderPath( Environment.SpecialFolder.UserProfile ) );

    /// <param name="home">The directory that replaces a leading <c>~</c> in path values.</param>
    internal static LaunchOptions Parse( string[] args, string home )
    {
        var options = new LaunchOptions( false, null, null, null, null, false );
        var language = RequestedLanguage( args );
        var seen = new HashSet<string>( StringComparer.Ordinal );
        for ( var index = 0; index < args.Length; index++ )
        {
            if ( args[index] == TokenNames.Character002DCharacter002D )
            {
                // No option takes positional arguments, so nothing may follow the end of the options.
                if ( index + 1 < args.Length )
                {
                    throw new ArgumentException( "Unexpected argument '" + args[index + 1] + "' after --." );
                }

                break;
            }

            var namedSession = args[index] == CliOptions.SessionFile ||
                               args[index]
                                   .StartsWith( "--session-file=", StringComparison.Ordinal );

            var (name, attached) = Split( args[index] );
            if ( name == CliOptions.RuntimeCapabilities )
            {
                throw new ArgumentException( WayscriberText.For( language ).Caption( WayscriberCaption.Capabilities ) );
            }

            if ( !ValueOptions.Contains( name ) && !Flags.Contains( name ) )
            {
                var message = CliSuggestions.Describe( language, CliCaption.UnknownOption, args[index], name.TrimStart( '-' ), OptionNames( ) );

                throw new ArgumentException( message );
            }

            if ( !seen.Add( name ) )
            {
                throw new ArgumentException( "Duplicate argument '" + name + "'." );
            }

            if ( Flags.Contains( name ) )
            {
                if ( attached is not null )
                {
                    throw new ArgumentException( name + " does not take a value." );
                }

                options = options.WithFlag( name );
                if ( name == CliOptions.Captures )
                {
                    options = options.WithCaptureSelector( args, ref index, language );
                }

                continue;
            }

            var value = attached ?? NextValue( args, ref index, name );
            if ( value.Length == 0 )
            {
                throw new ArgumentException( name + " requires a value." );
            }

            if ( name is CliOptions.Do or CliOptions.DaemonAction )
            {
                options = options.WithRemoteCommand( value, args, ref index, language );

                continue;
            }

            options = options.WithValue( name, value, home, language );
            if ( namedSession )
            {
                options = options with { NamedSession = true };
            }
        }

        options.ValidateWayscriber( seen.Count );
        options.ValidateDiagnosticOptions( seen );
        options.ValidateCaptureOptions( seen );
        options.ValidateQuestionOptions( seen );
        options.ValidateRemoteOptions( seen );
        options.ValidateStatusOptions( seen );

        return options
            .WithNamedSession( )
            .Validated( seen.Contains( CliOptions.DaemonToggle ) )
            .WithFrozenToggle( );
    }

    private static (string Name, string? Value) Split( string argument )
    {
        if ( ShortAliases.TryGetValue( argument, out var canonical ) )
        {
            return (canonical, null);
        }

        var separator = argument.StartsWith( "--", StringComparison.Ordinal ) ? argument.IndexOf( '=' ) : -1;
        if ( separator < 0 )
        {
            return (argument == CliOptions.SessionFile ? CliOptions.Session : argument, null);
        }

        var name = argument[..separator];

        return (name == CliOptions.SessionFile ? CliOptions.Session : name, argument[(separator + 1)..]);
    }

    private static string NextValue( string[] args, ref int index, string name )
    {
        // A separated value never starts with '-', so a missing value cannot swallow the next option; use --name=VALUE instead.
        if ( index + 1 >= args.Length ||
             args[index + 1]
                 .StartsWith( '-' ) )
        {
            throw new ArgumentException( name + " requires a value." );
        }

        index++;

        return args[index];
    }

    /// <remarks>
    /// The legacy daemon toggled on its configured activation signal. <c>--signal</c> delivers that same debounced toggle
    /// through the private activation socket instead of a PID lookup.
    /// </remarks>
    private LaunchOptions WithFlag( string name ) => name switch
    {
        CliOptions.InstallService
            or CliOptions.RemoveService
            or CliOptions.ServiceStatus
            or CliOptions.InstallDesktopEntry
            or CliOptions.RemoveDesktopEntry
            or CliOptions.NoEnable => WithSetupFlag( name ),
        CliOptions.NoTray => this with { NoTray = true },
        CliOptions.ImportWayscriber => this with { ImportWayscriber = true },
        CliOptions.DryRun => this with { DryRun = true },
        CliOptions.Active => this with { Active = true },
        CliOptions.Daemon => this with { Daemon = true },
        CliOptions.Verbose => this with { Verbose = true },
        CliOptions.Help => this with { Help = true },
        CliOptions.Version => this with { Version = true },
        CliOptions.PrintConfig => this with { PrintConfig = true },
        CliOptions.About => this with { About = true },
        CliOptions.ListCommands => this with { ListCommands = true },
        CliOptions.Status => this with { Status = true },
        CliOptions.Wait => this with { Wait = true },
        CliOptions.Region => this with { QuestionTarget = QuestionTarget.Region },
        CliOptions.Window => this with { QuestionTarget = QuestionTarget.Window },
        CliOptions.Now => this with { QuestionNow = true },
        CliOptions.ListLanguages => this with { ListLanguages = true },
        CliOptions.CheckUpdate => this with { CheckUpdate = true },
        CliOptions.Doctor => this with { Doctor = true },
        CliOptions.Json => this with { Json = true },
        CliOptions.Logs => this with { Logs = true },
        CliOptions.Follow => this with { FollowLog = true },
        CliOptions.CheckConfig => this with { CheckConfig = true },
        CliOptions.PrintKeymap => this with { PrintKeymap = true },
        CliOptions.Captures => this with { Captures = true },
        CliOptions.Frozen => this with { Frozen = true },
        CliOptions.Toggle => WithControl( DaemonControl.Toggle ),
        CliOptions.Stop => WithControl( DaemonControl.Stop ),
        CliOptions.Signal => WithControl( DaemonControl.Toggle ),
        CliOptions.Passthrough => WithControl( DaemonControl.TogglePassthrough ),

        // Wayscriber's names for the same requests.
        CliOptions.DaemonToggle => WithControl( DaemonControl.Toggle ),
        CliOptions.LightToggle => WithControl( DaemonControl.TogglePassthrough ),
        CliOptions.LightDrawOn => WithControl( DaemonControl.DrawOn ),
        CliOptions.LightDrawOff => WithControl( DaemonControl.DrawOff ),
        CliOptions.LightDrawToggle => WithControl( DaemonControl.DrawToggle ),
        CliOptions.Portal => this,
        CliOptions.Cli => this with { CliBinds = true },
        CliOptions.DrawOn => WithControl( DaemonControl.DrawOn ),
        CliOptions.DrawOff => WithControl( DaemonControl.DrawOff ),
        CliOptions.DrawToggle => WithControl( DaemonControl.DrawToggle ),
        CliOptions.DrawStroke => WithControl( DaemonControl.DrawStroke ),
        _ => WithSessionFlag( name )
    };

    private LaunchOptions WithControl( DaemonControl control )
    {
        if ( Control is not null )
        {
            throw new ArgumentException( "Use only one control request." );
        }

        return this with { Control = control };
    }

    private LaunchOptions WithValue( string name, string value, string home, string? language ) => name switch
    {
        CliOptions.Mode => this with { Mode = ParseMode( value ) },
        CliOptions.Language => this with { Language = ParseLanguage( value ) },
        CliOptions.Session => this with { Session = ConfigPaths.Expand( value, home, requireHome: true ) },
        CliOptions.Config => this with { Config = ConfigPaths.Expand( value, home, requireHome: true ) },
        CliOptions.LogFile => this with { LogFile = ConfigPaths.Expand( value, home, requireHome: true ) },
        CliOptions.RenameSession => WithSessionCommand( SessionCommand.Rename ) with { SessionName = value },
        CliOptions.Ask => this with { Question = value },
        CliOptions.Timeout => this with { QuestionTimeout = ParseQuestionTimeout( value, language ) },
        CliOptions.Origin => this with { RemoteOrigin = ParseRemoteOrigin( value, language ) },
        CliOptions.PrintBinds => this with { PrintBinds = ParseBinds( value ) },
        CliOptions.Lines => this with { LogLines = ParseLogLines( value, language ) },
        CliOptions.Completions => this with { Completions = ShellCompletions.Parse( value, language ) },
        _ => throw new ArgumentOutOfRangeException( nameof( name ), name, null )
    };

    // Takes a board's id, or a legacy mode word for a built-in board, case-insensitively.
    private static string ParseMode( string value ) => value
            .Trim( )
            .ToLowerInvariant( ) switch
    {
        TokenNames.Transparent or InteractionTokens.TokenNames.Default or ConfigTokens.TokenNames.Overlay => "overlay",
        TokenNames.Whiteboard or TokenNames.White or ProtocolNames.WhiteBoard => "whiteboard",
        TokenNames.Blackboard or TokenNames.Black or ProtocolNames.BlackBoard => "blackboard",
        var id when BoardTemplateConfig.ValidId( id ) => id,
        _ => throw new ArgumentException( "--mode requires a board id, such as overlay, whiteboard or blackboard." )
    };

    /// <summary><c>--frozen</c> makes the toggle one that opens the overlay frozen; with anything else it means nothing, so it is refused.</summary>
    private LaunchOptions WithFrozenToggle( )
    {
        if ( !Frozen )
        {
            return this;
        }

        return Control == DaemonControl.Toggle
            ? this with { Control = DaemonControl.ToggleFrozen }
            : throw new ArgumentException( "--frozen can be used only with --toggle." );
    }

    private LaunchOptions Validated( bool wayscriberToggle )
    {
        if ( NoTray && !Daemon )
        {
            throw new ArgumentException( "--no-tray requires --daemon." );
        }

        ValidateSetupOptions( );
        ValidateSessionOptions( );
        var overlayOptions = Active ||
                             Daemon ||
                             Mode is not null ||
                             Session is not null ||
                             LogFile is not null ||
                             Verbose ||
                             HasRuntimeOverrides ||
                             SessionAction is not null;

        if ( PrintConfig && (overlayOptions || Control is not null) )
        {
            throw new ArgumentException( "--print-config can be combined only with --config." );
        }

        if ( Control is not null && (overlayOptions || Config is not null) )
        {
            if ( wayscriberToggle )
            {
                throw new ArgumentException( WayscriberText.For( Language ).Caption( WayscriberCaption.ControlOverrides ) );
            }

            throw new ArgumentException( "Control requests cannot be combined with overlay options." );
        }

        if ( About && (overlayOptions || Control is not null || PrintConfig || Config is not null) )
        {
            throw new ArgumentException( "--about cannot be combined with launch, control or configuration options." );
        }

        ValidateCheckUpdate( overlayOptions );
        ValidateBindOptions( overlayOptions );
        ValidateListings( overlayOptions );
        ValidateDoctor( overlayOptions );
        ValidateJson( );

        if ( !HasAction )
        {
            throw new ArgumentException(
                "Use --active, --daemon, --toggle, --stop, --signal, --daemon-action NAME, --list-commands, --print-config or --about." );
        }

        return this;
    }

    private void ValidateCheckUpdate( bool overlayOptions )
    {
        if ( CheckUpdate &&
             (overlayOptions || Control is not null || PrintConfig || About || SessionAction is not null || Setup is not null) )
        {
            throw new ArgumentException( "--check-update cannot be combined with other actions or options." );
        }
    }

    private bool HasAction =>
        Active ||
        Freeze ||
        Daemon ||
        Control is not null ||
        RemoteCommand is not null ||
        Question is not null ||
        PrintConfig ||
        About ||
        CheckUpdate ||
        Help ||
        Version ||
        SessionAction is not null ||
        Setup is not null ||
        PrintBinds is not null ||
        ListCommands ||
        Status ||
        ListLanguages ||
        ImportWayscriber ||
        Doctor || Logs || CheckConfig || PrintKeymap || Captures || Completions is not null;
}
