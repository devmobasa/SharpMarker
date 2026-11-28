using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using SharpMarker.Config;

namespace SharpMarker.Tooling;

/// <summary>Start only owned diagnostic windows; require a rendered native frame and clean exit on every attempt.</summary>
public static class MacPreviewStartupCheck
{
    public static async Task<int> Run( string app, string output, string? requestedRuns )
    {
        if ( !OperatingSystem.IsMacOSVersionAtLeast( MinimumMacVersion ) || RuntimeInformation.ProcessArchitecture != Architecture.Arm64 )
        {
            throw new ArgumentException( "Run the Mac startup check on Apple Silicon with macOS 26 or later." );
        }

        var runs = ParseRuns( requestedRuns );
        var executable = ResolveExecutable( app );
        output = Path.GetFullPath( output );
        if ( File.Exists( output ) || Directory.Exists( output ) )
        {
            throw new ArgumentException( "Choose a new evidence folder." );
        }

        Directory.CreateDirectory( output );
        var attempts = new List<StartupAttempt>( );
        foreach ( var software in new[] { false, true } )
        {
            for ( var index = 1; index <= runs; index++ )
            {
                var attempt = await Launch( executable, output, software, index )
                    .ConfigureAwait( false );
                attempts.Add( attempt );
                Console.WriteLine( $"{attempt.Mode} {index}/{runs}: exit {attempt.ExitCode}, backend {attempt.Backend}, ready {attempt.Ready}" );
            }
        }

        await using var binary = File.OpenRead( executable );
        var digest = await SHA256
            .HashDataAsync( binary )
            .ConfigureAwait( false );
        var success = attempts.All( attempt => attempt.Ready );
        var receipt = new StartupReceipt( success, RuntimeInformation.OSDescription, Convert.ToHexStringLower( digest ), attempts );
        var json = JsonSerializer.Serialize( receipt, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase } );
        await File
            .WriteAllTextAsync( Path.Combine( output, ResultFile ), json )
            .ConfigureAwait( false );

        return success ? 0 : 1;
    }

    internal static int ParseRuns( string? value )
    {
        if ( value is null )
        {
            return DefaultRuns;
        }

        if ( !int.TryParse( value, out var runs ) || runs is < 1 or > MaximumRuns )
        {
            throw new ArgumentException( $"Runs must be between 1 and {MaximumRuns}." );
        }

        return runs;
    }

    private static string ResolveExecutable( string app )
    {
        var path = Path.GetFullPath( app );
        if ( Directory.Exists( path ) )
        {
            path = MacBundleNames.ExecutableIn( path );
        }

        if ( !File.Exists( path ) )
        {
            throw new ArgumentException( "The app executable does not exist: " + path );
        }

        return path;
    }

    private static async Task<StartupAttempt> Launch( string executable, string output, bool software, int index )
    {
        var mode = software ? SoftwareMode : DefaultMode;
        var start = new ProcessStartInfo( executable ) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
        start.ArgumentList.Add( MacPreviewProtocol.StartupProbeOption );
        if ( software )
        {
            start.ArgumentList.Add( MacPreviewProtocol.SoftwareOption );
        }

        using var child = new Process { StartInfo = start };
        child.Start( );
        var stdout = child.StandardOutput.ReadToEndAsync( );
        var stderr = child.StandardError.ReadToEndAsync( );
        using var timeout = new CancellationTokenSource( TimeSpan.FromSeconds( StartupTimeoutSeconds ) );
        try
        {
            await child
                .WaitForExitAsync( timeout.Token )
                .ConfigureAwait( false );
        }
        catch ( OperationCanceledException )
        {
            child.Kill( entireProcessTree: true );
            await child
                .WaitForExitAsync( )
                .ConfigureAwait( false );
        }

        var text = await stdout
            .ConfigureAwait( false );
        var errors = await stderr
            .ConfigureAwait( false );
        var log = $"{mode}-{index:00}.log";
        await File
            .WriteAllTextAsync( Path.Combine( output, log ), text + errors )
            .ConfigureAwait( false );
        var backend = Backend( text );
        var ready = IsReady( child.ExitCode, text, errors, backend, software );

        return new( mode, index, child.ExitCode, ready, backend, log );
    }

    private static string? Backend( string text )
    {
        var line = text.Split( '\n' ).FirstOrDefault( line => line.StartsWith( MacPreviewProtocol.BackendPrefix, StringComparison.Ordinal ) );

        return line?[MacPreviewProtocol.BackendPrefix.Length..].Trim( );
    }

    private static bool IsReady( int code, string text, string errors, string? backend, bool software ) => code == 0 &&
        text.Contains( MacPreviewProtocol.StartupReady, StringComparison.Ordinal ) && string.IsNullOrWhiteSpace( errors ) &&
        backend is "Metal" or "OpenGL" or "Software" && (!software || backend == "Software");

    private sealed record StartupAttempt( string Mode, int Attempt, int ExitCode, bool Ready, string? Backend, string Log );

    private sealed record StartupReceipt( bool Passed, string OS, string BinarySha256, IReadOnlyList<StartupAttempt> Attempts );

    private const int DefaultRuns = 10;

    private const int MaximumRuns = 50;

    private const int MinimumMacVersion = 26;

    private const int StartupTimeoutSeconds = 20;

    private const string DefaultMode = "default";

    private const string SoftwareMode = "software";

    private const string ResultFile = "result.json";
}
