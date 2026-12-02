using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Diagnostics;

namespace SharpMarker.Tooling;

/// <summary>
/// Starts the packaged app as a person would, in an isolated home, and requires it to render its panel, reach readiness and quit cleanly
/// within a time limit. Unlike the startup check, which opens its own window and session, the app composes its real panel, session and
/// native adapters.
/// </summary>
public static class MacPreviewLaunchCheck
{
    public static async Task<int> Run( string app, string output )
    {
        if ( !OperatingSystem.IsMacOSVersionAtLeast( MinimumMacVersion ) || RuntimeInformation.ProcessArchitecture != Architecture.Arm64 )
        {
            throw new ArgumentException( "Run the Mac launch check on Apple Silicon with macOS 26 or later." );
        }

        var executable = MacBundleNames.ExecutableIn( Path.GetFullPath( app ) );
        if ( !File.Exists( executable ) )
        {
            throw new ArgumentException( "Choose a packaged Mac preview bundle: " + executable );
        }

        output = Path.GetFullPath( output );
        if ( File.Exists( output ) || Directory.Exists( output ) )
        {
            throw new ArgumentException( "Choose a new evidence folder." );
        }

        Directory.CreateDirectory( output );
        var root = Directory.CreateTempSubdirectory( TemporaryPrefix ).FullName;
        try
        {
            var attempt = await TryLaunch( executable, root )
                .ConfigureAwait( false );

            return await RecordAsync( output, attempt )
                .ConfigureAwait( false );
        }
        finally
        {
            Directory.Delete( root, recursive: true );
        }
    }

    /// <summary>
    /// The app quit by itself with success, wrote no error, and wrote the ready line on a line of its own, which it does only after its
    /// panel rendered.
    /// </summary>
    internal static bool IsReady( LaunchAttempt attempt ) => attempt is { TimedOut: false, Failure: null, ExitCode: 0 } &&
        string.IsNullOrWhiteSpace( attempt.Errors ) && attempt.Output.Split( '\n' ).Any( line => line.TrimEnd( '\r' ) == MacPreviewProtocol.LaunchReady );

    private static async Task<LaunchAttempt> TryLaunch( string executable, string root )
    {
        try
        {
            return await Launch( executable, root )
                .ConfigureAwait( false );
        }
        catch ( Exception error ) when ( error is Win32Exception or InvalidOperationException or IOException )
        {
            return new( null, "", "", false, error.Message );
        }
    }

    private static async Task<LaunchAttempt> Launch( string executable, string root )
    {
        foreach ( var name in new[] { MacSmokeProtocol.HomeDirectory, TemporaryDirectory } )
        {
            Directory.CreateDirectory( Path.Combine( root, name ) );
        }

        var start = MacPreviewSmokeCheck.IsolatedStart( executable, root );
        start.ArgumentList.Add( MacPreviewProtocol.LaunchCheckOption );
        start.ArgumentList.Add( root );

        using var child = new Process { StartInfo = start };
        var output = new CapturedStream( );
        var errors = new CapturedStream( );
        child.OutputDataReceived += ( _, line ) => output.Add( line.Data );
        child.ErrorDataReceived += ( _, line ) => errors.Add( line.Data );
        child.Start( );
        child.StandardInput.Close( );
        child.BeginOutputReadLine( );
        child.BeginErrorReadLine( );

        var exited = await WaitForExitAsync( child )
            .ConfigureAwait( false );
        await DrainAsync( output, errors )
            .ConfigureAwait( false );

        return new( exited ? child.ExitCode : null, output.Text, errors.Text, !exited, null );
    }

    /// <summary>Waits for the app to quit by itself; one that outlives the limit is killed, with everything it started.</summary>
    private static async Task<bool> WaitForExitAsync( Process child )
    {
        using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( LaunchTimeoutSeconds ) );
        try
        {
            await child
                .WaitForExitAsync( timeout.Token )
                .ConfigureAwait( false );

            return true;
        }
        catch ( OperationCanceledException )
        {
            StopTree( child );

            return false;
        }
    }

    /// <summary>Kills the app and its descendants; one that quit in the meantime needs nothing more.</summary>
    private static void StopTree( Process child )
    {
        try
        {
            child.Kill( entireProcessTree: true );
        }
        catch ( InvalidOperationException )
        {
            // The app quit between the limit and the kill.
        }
    }

    /// <summary>Waits a bounded time for both streams to close; a descendant holding one open cannot stall the check.</summary>
    private static async Task DrainAsync( CapturedStream output, CapturedStream errors )
    {
        try
        {
            await Task
                .WhenAll( output.Closed, errors.Closed )
                .WaitAsync( TimeSpan.FromSeconds( DrainTimeoutSeconds ) )
                .ConfigureAwait( false );
        }
        catch ( TimeoutException )
        {
            // What arrived is kept; the verdict does not depend on a stream a descendant still holds.
        }
    }

    private static async Task<int> RecordAsync( string output, LaunchAttempt attempt )
    {
        await File
            .WriteAllTextAsync( Path.Combine( output, LogFile ), attempt.Output + attempt.Errors + attempt.Failure )
            .ConfigureAwait( false );

        var ready = IsReady( attempt );
        var receipt = new LaunchReceipt( ready, RuntimeInformation.OSDescription, attempt.ExitCode, attempt.TimedOut, attempt.Failure, LogFile );
        await File
            .WriteAllTextAsync( Path.Combine( output, ResultFile ), JsonSerializer.Serialize( receipt, ReceiptJson ) )
            .ConfigureAwait( false );

        Console.WriteLine( $"launch: exit {attempt.ExitCode?.ToString( ) ?? "none"}, timed out {attempt.TimedOut}, ready {ready}" );

        return ready ? 0 : 1;
    }

    internal sealed record LaunchAttempt( int? ExitCode, string Output, string Errors, bool TimedOut, string? Failure );

    private sealed record LaunchReceipt( bool Ready, string Os, int? ExitCode, bool TimedOut, string? Failure, string Log );

    /// <summary>One redirected stream, read line by line as it arrives, and whether it has closed.</summary>
    private sealed class CapturedStream
    {
        private readonly StringBuilder _text = new( );

        private readonly TaskCompletionSource _closed = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal Task Closed => _closed.Task;

        internal string Text
        {
            get
            {
                lock ( _text )
                {
                    return _text.ToString( );
                }
            }
        }

        internal void Add( string? line )
        {
            if ( line is null )
            {
                _closed.TrySetResult( );

                return;
            }

            lock ( _text )
            {
                _text.Append( line ).Append( '\n' );
            }
        }
    }

    private static readonly JsonSerializerOptions ReceiptJson = new( ) { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private const int MinimumMacVersion = 26;

    private const int LaunchTimeoutSeconds = 60;

    private const int DrainTimeoutSeconds = 5;

    private const string TemporaryDirectory = "tmp";

    private const string TemporaryPrefix = "wayscriber-launch-";

    private const string LogFile = "launch.log";

    private const string ResultFile = "result.json";
}
