using System.ComponentModel;
using System.Diagnostics;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Processes;

/// <summary>
/// The desktop helper that opens a URI when no portal answers, for the capture folder and the tray alike. Only its start is bounded: a
/// helper still running after that is waiting for the application it opened, such as an editor that does not fork, so it is left to run
/// and never killed, and the person's work in it is safe. It shares the overlay's output rather than a pipe, so nothing it or the
/// application writes can fill a pipe or break one when the overlay exits. It does not share the overlay's input, which may be a
/// terminal: it reads the end of its input at once.
/// </summary>
/// <param name="Program">The helper: <c>xdg-open</c>, or a stand-in in tests.</param>
/// <param name="Scope">
/// The <c>systemd-run</c> that starts the helper in a transient scope of its own, or null to start it directly. Stopping or restarting a
/// systemd service ends every process in its control group, so an editor the helper starts there would end with the daemon.
/// </param>
/// <param name="Session">
/// The <c>setsid</c> that starts the helper in a session of its own when there is no scope, or null to start it directly. A daemon run in a
/// terminal shares its process group with what it starts, so Ctrl+C or closing the terminal would also end an editor the helper starts.
/// </param>
public sealed record DesktopHelper( string Program, string? Scope = null, string? Session = null )
{
    /// <summary>The helper of this process: <c>xdg-open</c>, in a scope of its own under a systemd service, else in a session of its own.</summary>
    public static DesktopHelper ForThisProcess( ) => For( LocalNames.XdgOpen, Environment.GetEnvironmentVariable );

    /// <summary>
    /// <paramref name="program"/>, started in a scope of its own when <paramref name="environment"/> is a systemd service's, which has
    /// <c>INVOCATION_ID</c>, and <c>systemd-run</c> is on its search path; otherwise in a session of its own when <c>setsid</c> is; otherwise
    /// directly.
    /// </summary>
    public static DesktopHelper For( string program, Func<string, string?> environment )
    {
        var folders = (environment( EnvironmentNames.PATH ) ?? "").Split( ':', StringSplitOptions.RemoveEmptyEntries );
        string? Find( string tool ) => folders
            .Select( folder => Path.Combine( folder, tool ) )
            .FirstOrDefault( IsExecutable );

        var scope = string.IsNullOrEmpty( environment( EnvironmentNames.INVOCATIONID ) ) ? null : Find( LocalNames.SystemdRun );

        return new( program, scope, scope is null ? Find( LocalNames.Setsid ) : null );
    }

    /// <summary>
    /// Returns null once the helper has opened <paramref name="uri"/>, its one argument, or is still running after
    /// <paramref name="startup"/> (five seconds by default); else why it could not.
    /// </summary>
    public async Task<WorkerNotice?> OpenAsync( string uri, CancellationToken stop, TimeSpan? startup = null )
    {
        var child = new Process { StartInfo = Command( uri ) };
        try
        {
            stop.ThrowIfCancellationRequested( );
            child.Start( );
        }
        catch ( Exception error ) when ( error is Win32Exception or OperationCanceledException )
        {
            child.Dispose( );

            return ProcessNotices.Failure( error is Win32Exception ? ProcessFailure.Start : ProcessFailure.Canceled );
        }

        child.StandardInput.Close( );

        // The wait outlives this call, so the helper is reaped and released whenever the application lets it end.
        var exit = ExitCodeAsync( child );
        try
        {
            var code = await exit
                .WaitAsync( startup ?? TimeSpan.FromSeconds( LocalNames.StartupSeconds ), stop )
                .ConfigureAwait( false );

            return code == 0 ? null : new ProcessExitNotice( code );
        }
        catch ( TimeoutException )
        {
            return null;
        }
        catch ( OperationCanceledException )
        {
            return ProcessNotices.Failure( ProcessFailure.Canceled );
        }
    }

    /// <summary>
    /// The helper with <paramref name="uri"/> as its one argument. In a scope, <c>systemd-run</c> becomes the helper once the scope exists,
    /// and in a session, <c>setsid</c> becomes it once the session exists (a child of this process leads no process group, so it does not
    /// fork), so the start, the exit status and the shared output are the helper's own.
    /// </summary>
    private ProcessStartInfo Command( string uri )
    {
        if ( Scope is not null )
        {
            // systemd-run expands $VAR in the command it runs, where a doubled $ stands for one, so a path with a $ in it reaches the helper whole.
            return Start( Scope, ["--user", "--scope", "--quiet", "--collect", "--", Literal( Program ), Literal( uri )] );
        }

        return Session is null ? Start( Program, [uri] ) : Start( Session, ["--", Program, uri] );
    }

    private static ProcessStartInfo Start( string program, string[] arguments ) =>
        new( program, arguments ) { UseShellExecute = false, RedirectStandardInput = true };

    private static string Literal( string argument ) => argument.Replace( "$", "$$", StringComparison.Ordinal );

    private static bool IsExecutable( string file ) =>
        OperatingSystem.IsLinux( ) && File.Exists( file ) && (File.GetUnixFileMode( file ) & LocalNames.AnyExecute) != 0;

    private static async Task<int> ExitCodeAsync( Process child )
    {
        using ( child )
        {
            await child
                .WaitForExitAsync( CancellationToken.None )
                .ConfigureAwait( false );

            return child.ExitCode;
        }
    }
}

file static class LocalNames
{
    internal const UnixFileMode AnyExecute = UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute;

    internal const string Setsid = "setsid";

    internal const int StartupSeconds = 5;

    internal const string SystemdRun = "systemd-run";

    internal const string XdgOpen = "xdg-open";
}
