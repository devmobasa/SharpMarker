using System.Collections;
using System.Diagnostics;
using System.Text;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Tooling;

public sealed record CommandResult( int ExitCode, string Output, string Error );

/// <summary>Bounded commands own a private session and drain both streams concurrently.</summary>
public static class ToolProcess
{
    /// <param name="shared">
    /// A session the caller owns and kills. A command that exits cleanly leaves the processes it started in that session running,
    /// so build servers stay warm across commands; a timed-out, cancelled or refused command is still killed with the session.
    /// Without it, the command gets a private session that is killed when it ends.
    /// </param>
    /// <param name="killSharedOnFailure">
    /// When <c>false</c> and <paramref name="shared"/> is set, a failing or timed-out command kills only its own process group and
    /// leaves the wider shared-token sweep to the caller's outer cleanup, so concurrent sibling commands sharing that token are not killed early.
    /// </param>
    public static async Task<CommandResult> Run( string executable, IEnumerable<string> arguments, string? directory = null,
        IReadOnlyDictionary<string, string>? environment = null, TimeSpan? timeout = null, CancellationToken cancellation = default,
        int maxCharacters = 16 * 1024 * 1024, OwnedSessions? shared = null, bool killSharedOnFailure = true )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero( maxCharacters );
        using var root = new TemporaryDirectory( LocalNames.SmtoolCommand );
        var registry = Path.Combine( root.Root, PathNames.ProcessesJsonl );
        var sessions = shared ??
                       new OwnedSessions( registry, Guid
                           .NewGuid( )
                           .ToString( ConfigTokens.GuidFormats.Compact ) );

        var completed = false;
        var killAllOwned = shared is null || killSharedOnFailure;
        environment ??= Environment
            .GetEnvironmentVariables( )
            .Cast<DictionaryEntry>( )
            .ToDictionary( entry => ( string ) entry.Key, entry => ( string ) entry.Value!, StringComparer.Ordinal );

        using var child = sessions.Start( executable, arguments, directory ?? Environment.CurrentDirectory, environment );
        using var budget = CancellationTokenSource.CreateLinkedTokenSource( cancellation );
        budget.CancelAfter( timeout ?? TimeSpan.FromMinutes( 3 ) );
        using var drain = CancellationTokenSource.CreateLinkedTokenSource( cancellation );
        var capture = new CaptureLimit( maxCharacters );
        var stdout = new StringBuilder( );
        var stderr = new StringBuilder( );

        // Accessing redirected readers transfers their disposal to us; Process.Dispose does not close these streams.
        using var outputReader = child.StandardOutput;
        using var errorReader = child.StandardError;
        var output = Drain( outputReader, stdout, capture, drain.Token );
        var error = Drain( errorReader, stderr, capture, drain.Token );
        try
        {
            var exited = child.WaitForExitAsync( budget.Token );
            var waiting = new List<Task> { exited, output, error };
            while ( !exited.IsCompleted )
            {
                var finished = await Task
                    .WhenAny( waiting )
                    .ConfigureAwait( false );

                await finished.ConfigureAwait( false );
                waiting.Remove( finished );
            }

            await exited.ConfigureAwait( false );
            await FinishDrain( output, error, drain, sessions, child.Id, killAllOwned, cancellation )
                .ConfigureAwait( false );

            completed = true;

            return new( child.ExitCode, stdout.ToString( ), stderr.ToString( ) );
        }
        catch ( OperationCanceledException ) when ( !cancellation.IsCancellationRequested )
        {
            throw new TimeoutException( "Command exceeded its deadline: " + executable );
        }
        finally
        {
            if ( shared is null || !completed )
            {
                if ( !child.HasExited || !killAllOwned )
                {
                    // Stop the command before the wider sweep for detached helpers; both signals require the session's exact token.
                    sessions.KillOwnedGroup( child.Id );
                }

                if ( killAllOwned )
                {
                    sessions.Kill( );
                }
            }

            drain.Cancel( );
            if ( !child.HasExited )
            {
                child.Kill( entireProcessTree: true );
                await child
                    .WaitForExitAsync( )
                    .WaitAsync( TimeSpan.FromSeconds( 3 ) )
                    .ConfigureAwait( false );
            }

            await ObserveDrain( output, error )
                .ConfigureAwait( false );
        }
    }

    private sealed class CaptureLimit( int maximum )
    {
        private int _characters;

        internal void Append( StringBuilder destination, ReadOnlySpan<char> text )
        {
            if ( Interlocked.Add( ref _characters, text.Length ) > maximum )
            {
                throw new IOException( "Command output exceeds its safety cap." );
            }

            destination.Append( text );
        }
    }

    private static async Task Drain( StreamReader source, StringBuilder destination, CaptureLimit limit, CancellationToken cancellation )
    {
        var buffer = new char[4096];
        int count;
        while ( (count = await source
                    .ReadAsync( buffer, cancellation )
                    .ConfigureAwait( false )) >
                0 )
        {
            limit.Append( destination, buffer.AsSpan( 0, count ) );
        }
    }

    private static async Task FinishDrain( Task output, Task error, CancellationTokenSource drain, OwnedSessions sessions, int childGroup,
        bool killAllOwned, CancellationToken cancellation )
    {
        try
        {
            await Task
                .WhenAll( output, error )
                .WaitAsync( TimeSpan.FromSeconds( 1 ), cancellation )
                .ConfigureAwait( false );
        }
        catch ( TimeoutException )
        {
            // The command already exited cleanly. A pipe-holding descendant cannot turn it into a command timeout.
            if ( killAllOwned )
            {
                sessions.Kill( );
            }
            else
            {
                sessions.KillOwnedGroup( childGroup );
            }

            drain.Cancel( );
            await ObserveDrain( output, error )
                .ConfigureAwait( false );
        }
    }

    private static async Task ObserveDrain( Task output, Task error )
    {
        try
        {
            await Task
                .WhenAll( output, error )
                .ConfigureAwait( false );
        }
        catch ( Exception failure ) when ( failure is OperationCanceledException or IOException )
        {
            // The primary error or clean exit was handled by Run; observe both drain tasks before closing their streams.
        }
    }

    private static readonly Lazy<string> ResolvedDotnet = new( ( ) => ResolveDotnet( Environment.GetEnvironmentVariable, Environment.ProcessPath ) );

    /// <summary>
    /// The absolute .NET host, resolved once from this process's environment before any caller narrows a child's PATH. A bare
    /// <c>dotnet</c> would otherwise resolve to a fixture wrapper placed first in that PATH and recurse into itself.
    /// </summary>
    public static string Dotnet => ResolvedDotnet.Value;

    /// <summary>Order: <c>DOTNET</c>, <c>DOTNET_HOST_PATH</c> (set by <c>dotnet test</c>), a dotnet host running this process, then PATH.</summary>
    internal static string ResolveDotnet( Func<string, string?> read, string? processPath )
    {
        var path = read( "PATH" ) ?? "";
        foreach ( var candidate in new[] { read( "DOTNET" ), read( LocalNames.DOTNETHOSTPATH ) } )
        {
            if ( Absolute( candidate, path ) is { } explicitHost )
            {
                return explicitHost;
            }
        }

        if ( processPath is not null && Path.GetFileName( processPath ) == LocalNames.Dotnet && File.Exists( processPath ) )
        {
            return processPath;
        }

        return Absolute( "dotnet", path ) ?? "dotnet";
    }

    private static string? Absolute( string? candidate, string path )
    {
        if ( string.IsNullOrWhiteSpace( candidate ) )
        {
            return null;
        }

        if ( Path.IsPathFullyQualified( candidate ) )
        {
            return File.Exists( candidate ) ? candidate : null;
        }

        if ( candidate.Contains( '/' ) )
        {
            var relative = Path.GetFullPath( candidate );

            return File.Exists( relative ) ? relative : null;
        }

        return path
            .Split( ':', StringSplitOptions.RemoveEmptyEntries )
            .Select( directory => Path.Combine( directory, candidate ) )
            .FirstOrDefault( File.Exists );
    }
}

file static class LocalNames
{
    internal const string Dotnet = "dotnet";

    internal const string DOTNETHOSTPATH = "DOTNET_HOST_PATH";

    internal const string SmtoolCommand = "smtool-command-";
}
