using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using static SharpMarker.Tooling.ReceiptValues;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>Only private sessions with this invocation's exact token authorize group cleanup.</summary>
public sealed partial class OwnedSessions
{
    public const string TokenVariable = "WAYSCRIBER_PROCESS_TOKEN";

    public const string RegistryVariable = "WAYSCRIBER_PROCESS_REGISTRY";

    public const string AncestorsVariable = "WAYSCRIBER_PROCESS_ANCESTORS";

    private readonly Lock _registryLock = new( );

    public OwnedSessions( string registry, string token )
    {
        if ( !OperatingSystem.IsLinux( ) )
        {
            throw new PlatformNotSupportedException( "Private process sessions require Linux." );
        }

        ValidateToken( token );
        Registry = Path.GetFullPath( registry );
        Token = token;
        using ( File.Open( Registry, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read ) )
        {
            File.SetUnixFileMode( Registry, UnixFileMode.UserRead | UnixFileMode.UserWrite );
        }
    }

    public string Registry { get; }

    public string Token { get; }

    public Process StartLogged( string executable, IEnumerable<string> arguments, string directory, IReadOnlyDictionary<string, string> environment,
        string output, string error, bool input = false )
    {
        var logs = new Dictionary<string, string>( environment, StringComparer.Ordinal )
        {
            [LocalNames.SMTOOLSTDOUT] = Path.GetFullPath( output ),
            [LocalNames.SMTOOLSTDERR] = Path.GetFullPath( error )
        };

        // Direct file descriptors keep protocol tracing independent of managed pipe draining.
        var redirect = Path.GetFullPath( output ) == Path.GetFullPath( error )
            ? "exec \"$@\" >\"$SMTOOL_STDOUT\" 2>&1"
            : "exec \"$@\" >\"$SMTOOL_STDOUT\" 2>\"$SMTOOL_STDERR\"";

        return Start( PathNames.BinSh, new[] { CliOptions.C, redirect, LocalNames.SmtoolChild, executable }.Concat( arguments ), directory, logs, input );
    }

    public Process Start( string executable, IEnumerable<string> arguments, string directory, IReadOnlyDictionary<string, string> environment,
        bool input = false )
    {
        var info = new ProcessStartInfo( LocalNames.UsrBinSetsid )
        {
            UseShellExecute = false,
            WorkingDirectory = directory,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        // Construction already requires Linux; keep the property guarded for the platform analyzer too.
        if ( OperatingSystem.IsLinux( ) )
        {
            info.KillOnParentExit = true;
        }

        info.ArgumentList.Add( executable );
        foreach ( var argument in arguments )
        {
            info.ArgumentList.Add( argument );
        }

        info.Environment.Clear( );
        foreach ( var (key, value) in EnvironmentFor( environment ) )
        {
            info.Environment[key] = value;
        }

        // Started from the long-lived spawner thread, so a sandbox that dies with its parent lives as long as the tool.
        var child = ProcessSpawner.Run( ( ) => Process.Start( info ) ) ?? throw new IOException( "Could not start private session: " + executable );
        try
        {
            if ( !input )
            {
                child.StandardInput.Close( );
            }

            var proc = new ProcReader( );
            var identity = proc.Identity( child.Id );
            var deadline = Stopwatch.StartNew( );
            while ( identity is not null && (identity.Group != child.Id || identity.Session != child.Id) && deadline.Elapsed < TimeSpan.FromSeconds( 1 ) )
            {
                Thread.Sleep( 1 );
                identity = proc.Identity( child.Id );
            }

            if ( identity is not null && (identity.Group != child.Id || identity.Session != child.Id) )
            {
                throw new IOException( "Private helper did not enter its own process session." );
            }

            var record = new JsonObject
            {
                [LocalNames.Pid] = child.Id,
                [LocalNames.Group] = identity?.Group ?? child.Id,
                [PropertyNames.Session] = identity?.Session ?? child.Id,
                [LocalNames.Started] = identity?.Started ?? ""
            };

            lock ( _registryLock )
            {
                File.AppendAllText( Registry, record.ToJsonString( ) + "\n" );
            }

            return child;
        }
        catch
        {
            if ( !child.HasExited )
            {
                child.Kill( entireProcessTree: true );
            }

            child.Dispose( );

            throw;
        }
    }

    public Dictionary<string, string> EnvironmentFor( IReadOnlyDictionary<string, string> environment )
    {
        var result = new Dictionary<string, string>( environment, StringComparer.Ordinal );
        var ancestors = environment
            .GetValueOrDefault( AncestorsVariable, "" )
            .Split( ',', StringSplitOptions.RemoveEmptyEntries )
            .Append( environment.GetValueOrDefault( TokenVariable, "" ) )
            .Where( token => token.Length > 0 && token != Token )
            .Distinct( StringComparer.Ordinal )
            .ToArray( );

        foreach ( var ancestor in ancestors )
        {
            ValidateToken( ancestor );
        }

        if ( ancestors.Length > 32 )
        {
            throw new ArgumentException( "Private process ownership exceeds its nesting limit." );
        }

        result[AncestorsVariable] = string.Join( ',', ancestors );
        result[TokenVariable] = Token;
        result[RegistryVariable] = Registry;

        return result;
    }

    public static IReadOnlyList<int> EligibleGroups( string registry, string token, ProcReader? proc = null ) => Scan( registry, token, proc ).Eligible;

    /// <summary>
    /// The groups proven to be this run's, and the unsettled ones: they hold this run's token, but another member's environment
    /// could not be read, as happens for a moment while a helper is inside exec.
    /// </summary>
    internal static (int[] Eligible, int[] Unsettled) Scan( string registry, string token, ProcReader? proc = null, int? targetGroup = null )
    {
        ValidateToken( token );
        proc ??= new ProcReader( );

        // Validate the registry before inspecting or signaling anything. PID records alone never grant authority.
        foreach ( var line in File
                     .ReadLines( registry )
                     .Where( line => !string.IsNullOrWhiteSpace( line ) ) )
        {
            var record = JsonNode.Parse( line ) ?? throw new InvalidDataException( "Invalid private process registry." );
            _ = Number( record[LocalNames.Pid] );
            _ = Number( record[LocalNames.Group] );
            _ = Number( record[PropertyNames.Session] );
            _ = Text( record[LocalNames.Started] );
        }

        var members = proc
            .Pids.Select( pid => Member( proc, pid, token, targetGroup ) )
            .OfType<SessionMember>( )
            .ToArray( );

        var ownGroup = GetGroup( );
        var ownSession = GetSession( 0 );
        var groups = members
            .GroupBy( member => member.Identity.Group )
            .Where( group => group.Key > 1 && group.Key != ownGroup && group.All( member => member.Identity.Session != ownSession ) )
            .ToArray( );

        return (groups
            .Where( group => group.All( member => member.Ownership == Ownership.Owned ) )
            .Select( group => group.Key )
            .Order( )
            .ToArray( ), groups
            .Where( group => group.All( member => member.Ownership != Ownership.Foreign ) &&
                             group.Any( member => member.Ownership == Ownership.Owned ) &&
                             group.Any( member => member.Ownership == Ownership.Unread ) )
            .Select( group => group.Key )
            .Order( )
            .ToArray( ));
    }

    private enum Ownership
    {
        Owned, Foreign, Unread
    }

    private sealed record SessionMember( ProcessIdentity Identity, Ownership Ownership );

    private static SessionMember? Member( ProcReader proc, int pid, string token, int? targetGroup )
    {
        ProcessIdentity? identity;
        try
        {
            identity = proc.Identity( pid );
            if ( identity is null or { State: 'Z' or 'X' } || targetGroup is { } group && identity.Group != group )
            {
                return null;
            }

            if ( LinuxFiles.Read( proc.Entry( pid, "" ) )
                     .User !=
                 LinuxFiles.CurrentUser )
            {
                return new( identity, Ownership.Foreign );
            }
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or System.Text.DecoderFallbackException )
        {
            identity = proc.Identity( pid );

            return identity is null ? null : new( identity, Ownership.Foreign );
        }

        try
        {
            // Inside exec, a process's environment reads empty, or is refused, until its new image is in place.
            return new( identity, proc.HasRunToken( pid, token ) ? Ownership.Owned : proc.HasEnvironment( pid ) ? Ownership.Foreign : Ownership.Unread );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return new( identity, Ownership.Unread );
        }
    }

    public void Kill( )
    {
        var (eligible, unsettled) = Scan( Registry, Token );
        foreach ( var group in eligible.Concat( unsettled ) )
        {
            KillOwnedGroup( group );
        }
    }

    public void KillOwnedGroup( int group )
    {
        // Recheck immediately before the group signal; a reused PID or unrelated group never matches the token. A group left unproven
        // by a member inside exec is looked at again briefly instead of being left running.
        for ( var attempt = 0; ; attempt++ )
        {
            // A group signal only needs that group's members. Avoid reading every unrelated process's environment before stopping it.
            var (eligible, unsettled) = Scan( Registry, Token, targetGroup: group );
            if ( eligible.Contains( group ) )
            {
                if ( KillGroup( -group, 9 ) != 0 && Marshal.GetLastPInvokeError( ) != 3 )
                {
                    throw new IOException( "Could not stop an owned helper session.", Marshal.GetLastPInvokeError( ) );
                }

                return;
            }

            if ( !unsettled.Contains( group ) || attempt == 20 )
            {
                return;
            }

            Thread.Sleep( 5 );
        }
    }

    private static void ValidateToken( string token )
    {
        if ( string.IsNullOrWhiteSpace( token ) || token.Contains( '\0' ) || token.Contains( ',' ) || token.Length > 128 )
        {
            throw new ArgumentException( "Private cleanup requires a nonempty run token.", nameof( token ) );
        }
    }

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = NativeNames.Kill, SetLastError = true )]
    private static partial int KillGroup( int pid, int signal );

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = LocalNames.Getpgrp )]
    private static partial int GetGroup( );

    [LibraryImport( ConfigTokens.NativeNames.Libc, EntryPoint = LocalNames.Getsid, SetLastError = true )]
    private static partial int GetSession( int pid );
}

file static class LocalNames
{
    internal const string Getpgrp = "getpgrp";

    internal const string Getsid = "getsid";

    internal const string Group = "group";

    internal const string Pid = "pid";

    internal const string SmtoolChild = "smtool-child";

    internal const string SMTOOLSTDERR = "SMTOOL_STDERR";

    internal const string SMTOOLSTDOUT = "SMTOOL_STDOUT";

    internal const string Started = "started";

    internal const string UsrBinSetsid = "/usr/bin/setsid";
}
