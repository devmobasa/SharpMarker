using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using SharpMarker.Config;
using SharpMarker.Diagnostics;

namespace SharpMarker.Tooling;

/// <summary>Owner-invoked native diagnostics. Only child processes created here are stopped or killed.</summary>
public static partial class MacPreviewSmokeCheck
{
    public static async Task<int> Run( string app, string output, bool withScreen )
    {
        if ( !OperatingSystem.IsMacOSVersionAtLeast( MinimumMacVersion ) || RuntimeInformation.ProcessArchitecture != Architecture.Arm64 )
        {
            throw new ArgumentException( "Run the Mac smoke check on Apple Silicon with macOS 26 or later." );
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
        if ( !OperatingSystem.IsWindows( ) )
        {
            File.SetUnixFileMode( output, PrivateDirectory );
        }

        using var budget = new SignalBudget( TimeSpan.FromMinutes( CampaignTimeoutMinutes ) );
        var attempts = new List<SmokeAttempt>( );
        foreach ( var software in new[] { false, true } )
        {
            var attempt = await RunBackend( executable, output, software, withScreen, budget.Token )
                .ConfigureAwait( false );
            attempts.Add( attempt );
            Console.WriteLine( $"{attempt.Mode}: passed={attempt.Passed}, backend={attempt.Backend}" );
        }

        await using var binary = File.OpenRead( executable );
        var digest = await SHA256.HashDataAsync( binary )
            .ConfigureAwait( false );
        var passed = attempts.All( attempt => attempt.Passed );
        var receipt = new { passed, os = RuntimeInformation.OSDescription, binarySha256 = Convert.ToHexStringLower( digest ), withScreen, attempts };
        var json = JsonSerializer.Serialize( receipt, new JsonSerializerOptions { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase } );
        await File.WriteAllTextAsync( Path.Combine( output, MacSmokeProtocol.Result ), json )
            .ConfigureAwait( false );

        return passed ? 0 : 1;
    }

    internal static ProcessStartInfo CreateStart( string executable, string root, string phase, bool software )
    {
        var start = IsolatedStart( executable, root );
        start.ArgumentList.Add( MacSmokeProtocol.Option );
        start.ArgumentList.Add( phase );
        start.ArgumentList.Add( MacSmokeProtocol.ProfileOption );
        start.ArgumentList.Add( Path.Combine( root, ProfileDirectory ) );
        start.ArgumentList.Add( MacSmokeProtocol.OutputOption );
        start.ArgumentList.Add( Path.Combine( root, ArtifactDirectory ) );
        if ( software )
        {
            start.ArgumentList.Add( MacPreviewProtocol.SoftwareOption );
        }

        return start;
    }

    /// <summary>A start of the app whose home, temporary and XDG folders are under <paramref name="root"/>, away from the owner's.</summary>
    internal static ProcessStartInfo IsolatedStart( string executable, string root )
    {
        var home = Path.Combine( root, HomeDirectory );
        var temporary = Path.Combine( root, TemporaryDirectory ) + Path.DirectorySeparatorChar;
        var start = new ProcessStartInfo( executable )
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            WorkingDirectory = root
        };
        start.Environment["HOME"] = home;
        start.Environment["CFFIXED_USER_HOME"] = home;
        start.Environment["DOTNET_CLI_HOME"] = home;
        start.Environment["TMPDIR"] = temporary;
        start.Environment["XDG_CONFIG_HOME"] = Path.Combine( home, ".config" );
        start.Environment["XDG_STATE_HOME"] = Path.Combine( home, ".local", "state" );
        start.Environment["XDG_DATA_HOME"] = Path.Combine( home, ".local", "share" );
        start.Environment["XDG_CACHE_HOME"] = Path.Combine( home, ".cache" );
        start.Environment["AVALONIA_TELEMETRY_OPTOUT"] = "1";

        return start;
    }

    private static async Task<SmokeAttempt> RunBackend( string executable, string output, bool software, bool withScreen, CancellationToken stop )
    {
        var mode = software ? SoftwareMode : DefaultMode;
        var evidence = Path.Combine( output, mode );
        Directory.CreateDirectory( evidence );
        var root = Directory.CreateTempSubdirectory( TemporaryPrefix ).FullName;
        if ( !OperatingSystem.IsWindows( ) )
        {
            File.SetUnixFileMode( root, PrivateDirectory );
        }

        foreach ( var name in new[] { HomeDirectory, ProfileDirectory, ArtifactDirectory, TemporaryDirectory } )
        {
            Directory.CreateDirectory( Path.Combine( root, name ) );
        }

        var events = new List<MacSmokeEvent>( );
        var backends = new List<string>( );
        var processesPassed = true;
        try
        {
            foreach ( var phase in new[] { MacSmokeProtocol.Prepare, MacSmokeProtocol.Verify } )
            {
                processesPassed &= await RunPhase( executable, root, evidence, phase, software, events, backends, stop )
                    .ConfigureAwait( false );
            }

            events.Add( await RunSettings( executable, root, evidence, stop )
                .ConfigureAwait( false ) );
            foreach ( var phase in new[] { MacSmokeProtocol.Checkpoint, MacSmokeProtocol.Recover } )
            {
                processesPassed &= await RunPhase( executable, root, evidence, phase, software, events, backends, stop )
                    .ConfigureAwait( false );
            }

            if ( withScreen )
            {
                processesPassed &= await RunPhase( executable, root, evidence, MacSmokeProtocol.Screen, software, events, backends, stop )
                    .ConfigureAwait( false );
            }
            else
            {
                var skipped = ScreenSkips( );
                events.AddRange( skipped );
            }

            var report = MacPreviewSmokeReport.Aggregate( events, withScreen );
            foreach ( var item in report.Steps )
            {
                await File.WriteAllTextAsync( Path.Combine( evidence, item.Step + LogExtension ), MacSmokeProtocol.Encode( item ) + "\n" )
                    .ConfigureAwait( false );
            }

            return new( mode, processesPassed && report.Passed, string.Join( ", ", backends.Distinct( ) ), report.Steps );
        }
        finally
        {
            CopyTree( Path.Combine( root, ArtifactDirectory ), Path.Combine( evidence, ArtifactDirectory ) );
            CopyTree( Path.Combine( root, ProfileDirectory ), Path.Combine( evidence, ProfileDirectory ) );
            Directory.Delete( root, recursive: true );
        }
    }

    private static IEnumerable<MacSmokeEvent> ScreenSkips( ) => MacSmokeProtocol
        .PhaseSteps( MacSmokeProtocol.Screen )
        .Select( step => new MacSmokeEvent( step, MacSmokeProtocol.Skip,
            "Requires explicit --with-screen after granting Screen Recording access." ) );

    private static void CopyTree( string source, string destination )
    {
        Directory.CreateDirectory( destination );
        foreach ( var file in Directory.GetFiles( source ) )
        {
            File.Copy( file, Path.Combine( destination, Path.GetFileName( file ) ) );
        }

        foreach ( var directory in Directory.GetDirectories( source ) )
        {
            CopyTree( directory, Path.Combine( destination, Path.GetFileName( directory ) ) );
        }
    }

    private sealed record SmokeAttempt( string Mode, bool Passed, string Backend, IReadOnlyList<MacSmokeEvent> Steps );

    private const int MinimumMacVersion = 26;

    private const int CampaignTimeoutMinutes = 20;

    private const string HomeDirectory = MacSmokeProtocol.HomeDirectory;

    private const string ProfileDirectory = MacSmokeProtocol.ProfileDirectory;

    private const string ArtifactDirectory = MacSmokeProtocol.ArtifactDirectory;

    /// <summary>The temporary folder inside an isolated root, which <see cref="IsolatedStart"/> names as the app's TMPDIR.</summary>
    internal const string TemporaryDirectory = "tmp";

    private const string TemporaryPrefix = "wayscriber-smoke-";

    private const string DefaultMode = "default";

    private const string SoftwareMode = "software";

    private const string LogExtension = ".jsonl";

    private const UnixFileMode PrivateDirectory = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute;
}
