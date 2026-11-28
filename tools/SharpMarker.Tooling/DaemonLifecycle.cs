using System.Diagnostics;

namespace SharpMarker.Tooling;

/// <summary>
/// Stops installation daemons with SIGTERM, which saves their sessions, and restarts them on the active release. A
/// service-owned daemon stays under systemd; other replacements start detached with the old environment, outside any cleanup scope.
/// </summary>
public sealed class DaemonLifecycle( ProcReader? reader = null )
{
    private const string Detach = "exec \"$@\" </dev/null >/dev/null 2>&1";

    private readonly ProcReader _reader = reader ?? new( );

    public async Task<int> Restart( string releases, string launcher, bool stopOnly = false, TextWriter? output = null,
        CancellationToken cancellation = default )
    {
        output ??= Console.Out;
        var active = Path.GetDirectoryName( LinuxFiles.Resolve( launcher ) );
        var candidates = _reader
            .FindDaemons( releases )
            .Where( daemon => stopOnly || daemon.Release != active )
            .ToArray( );

        var status = 0;
        foreach ( var daemon in candidates )
        {
            bool service;
            try
            {
                service = ServiceOwned( daemon );
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
            {
                await output
                    .WriteLineAsync( $"Cannot read cgroup metadata for the Wayscriber daemon (pid {daemon.Identity.Pid}): {error.Message} " +
                                     "No replacement was started; repeat the update after checking the running daemon." )
                    .ConfigureAwait( false );

                status = 1;

                continue;
            }

            if ( Exited( daemon.Identity ) )
            {
                await output
                    .WriteLineAsync( $"The Wayscriber daemon (pid {daemon.Identity.Pid}) already exited; no replacement was started." )
                    .ConfigureAwait( false );

                continue;
            }

            if ( service )
            {
                if ( !await ControlService( daemon, stopOnly, output, cancellation )
                        .ConfigureAwait( false ) )
                {
                    status = 1;
                }
                else if ( !stopOnly &&
                          await WaitForReplacement( releases, active, daemon.Identity, cancellation )
                              .ConfigureAwait( false ) is null )
                {
                    await output
                        .WriteLineAsync( "The service restart completed, but the new Wayscriber daemon did not report running. " +
                                         "Check `systemctl --user status wayscriber.service` and restart the service." )
                        .ConfigureAwait( false );

                    status = 1;
                }

                continue;
            }

            var pid = daemon.Identity.Pid;
            var plan = stopOnly ? null : Plan( launcher, daemon );
            if ( plan?.Refusal is { } refusal )
            {
                await output
                    .WriteLineAsync( $"The Wayscriber daemon (pid {pid}) was left running: {refusal} " +
                                     "Restart it manually with `wayscriber --stop` and then `wayscriber --daemon`." )
                    .ConfigureAwait( false );

                status = 1;

                continue;
            }

            if ( !await Stop( daemon.Identity, cancellation: cancellation )
                    .ConfigureAwait( false ) )
            {
                await output
                    .WriteLineAsync( $"The Wayscriber daemon (pid {pid}) did not stop within 40 s; " +
                                     "it was left running. Run `wayscriber --stop` and then `wayscriber --daemon`." )
                    .ConfigureAwait( false );

                status = 1;

                continue;
            }

            if ( plan is null )
            {
                await output
                    .WriteLineAsync( $"Stopped the Wayscriber daemon (pid {pid}); its session was saved." )
                    .ConfigureAwait( false );

                continue;
            }

            if ( !await Replace( releases, active, daemon, plan, output, cancellation )
                    .ConfigureAwait( false ) )
            {
                status = 1;
            }
        }

        return status;
    }

    private bool ServiceOwned( DaemonProcess daemon )
    {
        var groups = File
            .ReadAllLines( _reader.Entry( daemon.Identity.Pid, "cgroup" ) )
            .Select( line => line.Split( ':', 3 ) )
            .ToArray( );

        if ( groups.Length == 0 ||
             groups.Any( fields => fields.Length != 3 ||
                                   !fields[2]
                                       .StartsWith( '/' ) ) )
        {
            throw new IOException( "Missing or malformed process cgroup metadata." );
        }

        return groups.Any( fields => fields[2]
            .Split( '/' )
            .Contains( LocalNames.WayscriberService, StringComparer.Ordinal ) );
    }

    private static async Task<bool> ControlService( DaemonProcess daemon, bool stopOnly, TextWriter output, CancellationToken cancellation )
    {
        var action = stopOnly ? "stop" : "restart";
        try
        {
            var environment = RestartEnvironment( daemon );
            var systemctl = FindExecutable( "systemctl", environment ) ?? throw new IOException( "systemctl was not found in the daemon's PATH." );
            var result = await ToolProcess
                .Run( systemctl, [LocalNames.User, action, LocalNames.WayscriberService], environment: environment, timeout: TimeSpan.FromSeconds( 55 ),
                    cancellation: cancellation )
                .ConfigureAwait( false );

            await output
                .WriteLineAsync( result.ExitCode == 0
                    ? $"Completed systemctl --user {action} wayscriber.service (previous pid {daemon.Identity.Pid})."
                    : $"systemctl --user {action} wayscriber.service failed ({result.ExitCode}): {result.Error.Trim( )}" )
                .ConfigureAwait( false );

            return result.ExitCode == 0;
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or TimeoutException )
        {
            await output
                .WriteLineAsync( $"Cannot {action} wayscriber.service: {error.Message}" )
                .ConfigureAwait( false );

            return false;
        }
    }

    /// <summary>Everything a restart needs is resolved before the old daemon is stopped.</summary>
    private sealed record RestartPlan(
        string Launcher,
        string Setsid,
        IReadOnlyDictionary<string, string> Environment,
        IReadOnlyList<string> Dropped,
        string? Refusal );

    private static RestartPlan Plan( string launcher, DaemonProcess daemon )
    {
        var environment = RestartEnvironment( daemon );
        var setsid = FindExecutable( "setsid", environment ) ?? FindExecutable( "setsid", ToolEnvironment( ) );
        string? refusal = null;
        if ( !daemon.ArgumentsExact )
        {
            refusal = "its arguments are not valid UTF-8 and cannot be passed to a replacement unchanged.";
        }
        else if ( setsid is null )
        {
            refusal = "setsid was not found in the daemon's PATH or this tool's PATH, so a replacement could not be detached.";
        }

        return new( launcher, setsid ?? "", environment, daemon.UnrepresentableEnvironment, refusal );
    }

    private async Task<bool> Replace( string releases, string? active, DaemonProcess daemon, RestartPlan plan, TextWriter output,
        CancellationToken cancellation )
    {
        if ( plan.Dropped.Count > 0 )
        {
            await output
                .WriteLineAsync( "The replacement daemon omits environment entries that are not valid UTF-8: " + string.Join( ", ", plan.Dropped ) )
                .ConfigureAwait( false );
        }

        var usedSession = await Start( plan, daemon, sessionLauncher: true, cancellation )
            .ConfigureAwait( false );

        var replacement = await WaitForReplacement( releases, active, daemon.Identity, cancellation )
            .ConfigureAwait( false );

        if ( replacement is null && usedSession )
        {
            await Start( plan, daemon, sessionLauncher: false, cancellation )
                .ConfigureAwait( false );

            replacement = await WaitForReplacement( releases, active, daemon.Identity, cancellation )
                .ConfigureAwait( false );
        }

        if ( replacement is null )
        {
            await output
                .WriteLineAsync( "Stopped the old Wayscriber daemon, but the new one did not report running. " + "Start it with `wayscriber --daemon`." )
                .ConfigureAwait( false );

            return false;
        }

        await output
            .WriteLineAsync( $"Restarted the Wayscriber daemon on the new build (pid {daemon.Identity.Pid} → {replacement.Pid})." )
            .ConfigureAwait( false );

        return true;
    }

    private async Task<ProcessIdentity?> WaitForReplacement( string releases, string? active, ProcessIdentity previous, CancellationToken cancellation )
    {
        var begun = Stopwatch.GetTimestamp( );
        while ( Stopwatch.GetElapsedTime( begun ) < TimeSpan.FromSeconds( 5 ) )
        {
            var candidate = _reader
                .FindDaemons( releases )
                .FirstOrDefault( daemon =>
                    daemon.Release == active &&
                    (daemon.Identity.Pid != previous.Pid || daemon.Identity.Started != previous.Started) &&
                    daemon.Identity.State is not ('Z' or 'X') );

            if ( candidate is not null )
            {
                return candidate.Identity;
            }

            await Task
                .Delay( 50, cancellation )
                .ConfigureAwait( false );
        }

        return null;
    }

    /// <summary>Start the installed launcher detached, as the old daemon was; returns whether uwsm-app was used.</summary>
    public static Task<bool> Start( string launcher, DaemonProcess daemon, bool sessionLauncher = true, CancellationToken cancellation = default )
    {
        var plan = Plan( launcher, daemon );
        if ( plan.Refusal is { } refusal )
        {
            throw new IOException( "Cannot start the replacement daemon: " + refusal );
        }

        return Start( plan, daemon, sessionLauncher, cancellation );
    }

    private static async Task<bool> Start( RestartPlan plan, DaemonProcess daemon, bool sessionLauncher, CancellationToken cancellation )
    {
        var session = sessionLauncher ? FindExecutable( LocalNames.UwsmApp, plan.Environment ) : null;
        var command = new List<string>( );
        if ( session is not null )
        {
            command.AddRange( [session, "--"] );
        }

        command.Add( plan.Launcher );
        command.AddRange( daemon.Arguments );
        var directory = Directory.Exists( daemon.Directory ) ? daemon.Directory : plan.Environment.GetValueOrDefault( PropertyNames.HOME, "/" );
        var info = new ProcessStartInfo( plan.Setsid )
        {
            UseShellExecute = false,
            WorkingDirectory = directory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach ( var argument in new[] { LocalNames.Fork, "/bin/sh", CliOptions.C, Detach, LocalNames.SmtoolDaemon }.Concat( command ) )
        {
            info.ArgumentList.Add( argument );
        }

        info.Environment.Clear( );
        foreach ( var (key, value) in plan.Environment )
        {
            info.Environment[key] = value;
        }

        // setsid forks the durable daemon into its own session and exits. That child is never registered for cleanup.
        using var starter = Process.Start( info ) ?? throw new IOException( "Cannot start the replacement daemon." );
        starter.StandardInput.Close( );
        await starter
            .WaitForExitAsync( cancellation )
            .WaitAsync( TimeSpan.FromSeconds( 5 ), cancellation )
            .ConfigureAwait( false );

        if ( starter.ExitCode != 0 )
        {
            var message = await starter
                .StandardError.ReadToEndAsync( cancellation )
                .WaitAsync( TimeSpan.FromSeconds( 1 ), cancellation )
                .ConfigureAwait( false );

            throw new IOException( "Cannot start the replacement daemon: " + message );
        }

        return session is not null;
    }

    private static IReadOnlyDictionary<string, string> RestartEnvironment( DaemonProcess daemon )
    {
        if ( daemon.Environment.Count > 0 || daemon.UnrepresentableEnvironment.Count > 0 )
        {
            return daemon.Environment;
        }

        // Only an unreadable daemon environment falls back to this tool's, without its private cleanup scope.
        var environment = ToolEnvironment( );
        foreach ( var name in new[] { OwnedSessions.TokenVariable, OwnedSessions.RegistryVariable, OwnedSessions.AncestorsVariable } )
        {
            environment.Remove( name );
        }

        return environment;
    }

    private static Dictionary<string, string> ToolEnvironment( ) => Environment
        .GetEnvironmentVariables( )
        .Cast<System.Collections.DictionaryEntry>( )
        .ToDictionary( entry => ( string ) entry.Key, entry => ( string ) entry.Value!, StringComparer.Ordinal );

    private static string? FindExecutable( string name, IReadOnlyDictionary<string, string> environment )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "Daemon launch requires Linux." );
        }

        foreach ( var directory in environment
                     .GetValueOrDefault( PropertyNames.PATH, "/usr/bin:/bin" )
                     .Split( ':' ) )
        {
            if ( !Path.IsPathFullyQualified( directory ) )
            {
                continue;
            }

            var path = Path.Combine( directory, name );
            if ( File.Exists( path ) &&
                 (File.GetUnixFileMode( path ) & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0 )
            {
                return path;
            }
        }

        return null;
    }

    public async Task<bool> Stop( ProcessIdentity identity, TimeSpan? timeout = null, CancellationToken cancellation = default )
    {
        if ( Exited( identity ) )
        {
            return true;
        }

        using var descriptor = ProcessSignal.Open( identity );
        if ( descriptor.Exited || Exited( identity ) )
        {
            return true;
        }

        ProcessSignal.Terminate( descriptor );
        var begun = Stopwatch.GetTimestamp( );
        var budget = timeout ?? TimeSpan.FromSeconds( 40 );
        while ( Stopwatch.GetElapsedTime( begun ) < budget )
        {
            if ( Exited( identity ) )
            {
                return true;
            }

            await Task
                .Delay( TimeSpan.FromMilliseconds( 50 ), cancellation )
                .ConfigureAwait( false );
        }

        return Exited( identity );
    }

    private bool Exited( ProcessIdentity identity )
    {
        var current = _reader.Identity( identity.Pid );
        if ( current is null or { State: 'Z' or 'X' } )
        {
            return true;
        }

        return current.Started != identity.Started || current.Group != identity.Group || current.Session != identity.Session;
    }
}

file static class LocalNames
{
    internal const string Fork = "--fork";

    internal const string WayscriberService = "wayscriber.service";

    internal const string SmtoolDaemon = "smtool-daemon";

    internal const string User = "--user";

    internal const string UwsmApp = "uwsm-app";
}
