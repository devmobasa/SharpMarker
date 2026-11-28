using System.Diagnostics;

namespace SharpMarker.TestSupport;

/// <summary>The subprocess used by daemon fixtures, with its output and owner diagnostics kept together.</summary>
internal static class DaemonControlClient
{
    // The daemon permits 10 s of startup and 3 s for the reply; the fixture also starts a managed CLI process.
    private static readonly TimeSpan ClientTimeout = TimeSpan.FromSeconds( 15 );

    internal static async Task WaitAsync( Process client, Func<string> ownerDiagnostics, CancellationToken stop, TimeSpan? timeout = null )
    {
        using var stdout = client.StandardOutput;
        using var stderr = client.StandardError;
        var output = stdout.ReadToEndAsync( CancellationToken.None );
        var error = stderr.ReadToEndAsync( CancellationToken.None );
        Exception? failure = null;
        try
        {
            await client
                .WaitForExitAsync( stop )
                .WaitAsync( timeout ?? ClientTimeout, stop );
        }
        catch ( Exception problem ) when ( problem is TimeoutException or OperationCanceledException )
        {
            failure = problem;
        }
        finally
        {
            await StopAsync( client );
        }

        var capturedOutput = await output;
        var capturedError = await error;
        var diagnostics = Describe( client.Id, capturedOutput, capturedError, ReadOwner( ownerDiagnostics ) );
        if ( failure is OperationCanceledException canceled )
        {
            throw new OperationCanceledException( diagnostics, canceled, stop );
        }

        if ( failure is TimeoutException timedOut )
        {
            throw new TimeoutException( diagnostics, timedOut );
        }

        Assert.True( client.ExitCode == 0, diagnostics );
    }

    private static async Task StopAsync( Process client )
    {
        if ( !client.HasExited )
        {
            try
            {
                client.Kill( entireProcessTree: true );
            }
            catch ( InvalidOperationException ) when ( client.HasExited )
            {
                // The client exited between the check and the kill.
            }
        }

        // Cleanup and pipe draining must still finish when the overall test token has expired.
        await client.WaitForExitAsync( CancellationToken.None );
    }

    private static string ReadOwner( Func<string> read )
    {
        try
        {
            return read( );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return $"Could not read owner diagnostics: {error}";
        }
    }

    private static string Describe( int pid, string output, string error, string owner ) =>
        $"Control client {pid} finished with its captured diagnostics.\nstdout:\n{output}\nstderr:\n{error}\nowner:\n{owner}";
}
