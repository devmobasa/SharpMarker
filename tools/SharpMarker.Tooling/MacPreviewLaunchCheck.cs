using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Diagnostics;

namespace SharpMarker.Tooling;

/// <summary>
/// Starts the packaged app as a person would, in an isolated home, and requires it to reach panel readiness and quit cleanly. Unlike the
/// startup check, which opens its own window and session, the app composes its real panel, session and native adapters.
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
            var attempt = await Launch( executable, root )
                .ConfigureAwait( false );

            await File
                .WriteAllTextAsync( Path.Combine( output, LogFile ), attempt.Output + attempt.Errors )
                .ConfigureAwait( false );
            var ready = IsReady( attempt.ExitCode, attempt.Output, attempt.Errors );
            var receipt = new LaunchReceipt( ready, RuntimeInformation.OSDescription, attempt.ExitCode, attempt.TimedOut, LogFile );
            var json = JsonSerializer.Serialize( receipt, ReceiptJson );
            await File
                .WriteAllTextAsync( Path.Combine( output, ResultFile ), json )
                .ConfigureAwait( false );
            Console.WriteLine( $"launch: exit {attempt.ExitCode}, ready {ready}" );

            return ready ? 0 : 1;
        }
        finally
        {
            Directory.Delete( root, recursive: true );
        }
    }

    /// <summary>The app reached panel readiness, said so, wrote no error and quit with success.</summary>
    internal static bool IsReady( int code, string output, string errors ) =>
        code == 0 && output.Contains( MacPreviewProtocol.LaunchReady, StringComparison.Ordinal ) && string.IsNullOrWhiteSpace( errors );

    private static async Task<LaunchAttempt> Launch( string executable, string root )
    {
        foreach ( var name in new[] { MacSmokeProtocol.HomeDirectory, TemporaryDirectory } )
        {
            Directory.CreateDirectory( Path.Combine( root, name ) );
        }

        var start = MacPreviewSmokeCheck.IsolatedStart( executable, root );
        start.ArgumentList.Add( MacPreviewProtocol.LaunchCheckOption );

        using var child = new Process { StartInfo = start };
        child.Start( );
        child.StandardInput.Close( );
        var output = child.StandardOutput.ReadToEndAsync( );
        var errors = child.StandardError.ReadToEndAsync( );
        var timedOut = !await WaitForExitAsync( child )
            .ConfigureAwait( false );

        return new( child.ExitCode, await output.ConfigureAwait( false ), await errors.ConfigureAwait( false ), timedOut );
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
            child.Kill( entireProcessTree: true );
            await child
                .WaitForExitAsync( )
                .ConfigureAwait( false );

            return false;
        }
    }

    private sealed record LaunchAttempt( int ExitCode, string Output, string Errors, bool TimedOut );

    private sealed record LaunchReceipt( bool Ready, string Os, int ExitCode, bool TimedOut, string Log );

    private static readonly JsonSerializerOptions ReceiptJson = new( ) { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    private const int MinimumMacVersion = 26;

    private const int LaunchTimeoutSeconds = 60;

    private const string TemporaryDirectory = "tmp";

    private const string TemporaryPrefix = "wayscriber-launch-";

    private const string LogFile = "launch.log";

    private const string ResultFile = "result.json";
}
