using SharpMarker.Config;

namespace SharpMarker.App;

internal enum SessionCommand
{
    Info, Clear, ClearTools, Rename
}

internal sealed partial record LaunchOptions
{
    internal SessionCommand? SessionAction { get; init; }

    internal string? SessionName { get; init; }

    internal bool? ResumeSession { get; init; }

    internal bool? ExitAfterCapture { get; init; }

    internal bool Freeze { get; init; }

    internal bool FreezeOnShow { get; init; }

    internal bool HasRuntimeOverrides => ResumeSession is not null || ExitAfterCapture is not null || Freeze || FreezeOnShow || NoTray;

    internal bool NamedSession { get; init; }

    private LaunchOptions WithNamedSession( ) => NamedSession && SessionAction is null && ResumeSession is null ? this with { ResumeSession = true } : this;

    private LaunchOptions WithSessionFlag( string name ) => name switch
    {
        CliOptions.SessionInfo => WithSessionCommand( SessionCommand.Info ),
        CliOptions.ClearSession => WithSessionCommand( SessionCommand.Clear ),
        CliOptions.ClearToolState => WithSessionCommand( SessionCommand.ClearTools ),
        CliOptions.ResumeSession => WithResume( true ),
        CliOptions.NoResumeSession => WithResume( false ),
        CliOptions.ExitAfterCapture => WithCaptureExit( true ),
        CliOptions.NoExitAfterCapture => WithCaptureExit( false ),
        CliOptions.Freeze => this with { Freeze = true },
        CliOptions.FreezeOnShow => this with { FreezeOnShow = true },
        _ => throw new ArgumentOutOfRangeException( nameof( name ), name, null )
    };

    private LaunchOptions WithSessionCommand( SessionCommand command ) => SessionAction is null
        ? this with { SessionAction = command }
        : throw new ArgumentException( "Use only one session command." );

    private LaunchOptions WithResume( bool resume ) => ResumeSession is null
        ? this with { ResumeSession = resume }
        : throw new ArgumentException( "--resume-session conflicts with --no-resume-session." );

    private LaunchOptions WithCaptureExit( bool exit ) => ExitAfterCapture is null
        ? this with { ExitAfterCapture = exit }
        : throw new ArgumentException( "--exit-after-capture conflicts with --no-exit-after-capture." );

    private void ValidateSessionOptions( )
    {
        if ( SessionAction is not null &&
             (Active || Daemon || Control is not null || Mode is not null || LogFile is not null || Verbose || Frozen || HasRuntimeOverrides) )
        {
            throw new ArgumentException( "Session commands cannot be combined with launch or control options." );
        }

        ValidateRenameOptions( );
        ValidateResumeOptions( );
        ValidateFreezeOptions( );
    }

    private void ValidateRenameOptions( )
    {
        if ( SessionAction == SessionCommand.Rename && Session is null )
        {
            throw new ArgumentException( "--rename-session requires --session or --session-file." );
        }

        if ( SessionAction == SessionCommand.Rename &&
             (string.IsNullOrWhiteSpace( SessionName ) || SessionName.Length > 64 || SessionName.Any( char.IsControl )) )
        {
            throw new ArgumentException( "--rename-session requires a name of 1 to 64 characters without control characters." );
        }
    }

    private void ValidateResumeOptions( )
    {
        if ( ResumeSession == false && Session is not null )
        {
            throw new ArgumentException( "--no-resume-session conflicts with an explicit session file." );
        }

        if ( HasRuntimeOverrides && (!Active && !Daemon && !Freeze || Control is not null || PrintConfig || About) )
        {
            throw new ArgumentException( "Session resume and capture exit overrides require --active or --daemon." );
        }
    }

    private void ValidateFreezeOptions( )
    {
        if ( Freeze && Daemon )
        {
            throw new ArgumentException( "--freeze conflicts with --daemon; use --freeze-on-show for daemon activations." );
        }

        if ( FreezeOnShow && (!Daemon || Active || Freeze) )
        {
            throw new ArgumentException( "--freeze-on-show requires --daemon without --active or --freeze." );
        }
    }

    internal AppConfig ForRuntime( AppConfig config )
    {
        if ( ResumeSession is { } resume )
        {
            config = config with { Session = config.Session with { Save = resume, RestoreOnStart = resume } };
        }

        return Language is null ? config : config with { Ui = config.Ui with { Language = Language } };
    }

    internal AppConfig ForPersistence( AppConfig config, AppConfig authored )
    {
        if ( ResumeSession is not null )
        {
            config = config with { Session = config.Session with { Save = authored.Session.Save, RestoreOnStart = authored.Session.RestoreOnStart } };
        }

        return Language is null ? config : config with { Ui = config.Ui with { Language = authored.Ui.Language } };
    }
}
