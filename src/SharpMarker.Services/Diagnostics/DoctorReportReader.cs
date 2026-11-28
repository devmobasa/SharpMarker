using System.Text.Json;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Images;
using SharpMarker.Services.Processes;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Diagnostics;

/// <summary>
/// Settings reads the report from the overlay executable of its own release: only that process can list the compositor's Wayland
/// globals, and its build is the one to report. The executable is found beside the companion folder, never on PATH.
/// </summary>
public sealed class DoctorReportReader( HelperCommand command, IProcessRunner? runner = null )
{
    /// <summary>How long the whole report may take; each question inside it has its own shorter limit.</summary>
    public static readonly TimeSpan Deadline = TimeSpan.FromSeconds( 20 );

    private const int OutputBytes = 1024 * 1024;

    /// <summary>
    /// The overlay entrypoint selected by the companion's layout: a marked local release, a package library, or a publish folder.
    /// A managed publish uses its assembly under the same dotnet host. No entrypoint may resolve outside its release.
    /// </summary>
    public static DoctorReportReader? Beside( string companionDirectory, string? processPath )
    {
        try
        {
            var release = NativeFiles.ResolvePath( Path.Combine( companionDirectory, DoctorNames.ParentDirectory ) );
            if ( ConfigTokens.ReleasePaths.IsPackageDirectory( release ) )
            {
                return ExecutableReport( release, ConfigTokens.PathNames.Wayscriber );
            }

            if ( NativeFiles.Identity( Path.Combine( release, ConfigTokens.ReleasePaths.Marker ) ) is not null )
            {
                return ExecutableReport( release, ConfigTokens.ProtocolNames.AppId );
            }

            return PublishedReport( release, processPath );
        }
        catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException )
        {
            return null;
        }
    }

    private static DoctorReportReader? PublishedReport( string release, string? processPath )
    {
        var assembly = Path.Combine( release, LocalNames.SharpMarkerAppDll );
        if ( processPath is not null && Path.GetFileName( processPath ) == ConfigTokens.PathNames.Dotnet && File.Exists( assembly ) )
        {
            var resolved = ResolveEntrypoint( release, LocalNames.SharpMarkerAppDll );

            return resolved is null ? null : new( new( processPath, [resolved, .. Arguments] ) );
        }

        return ExecutableReport( release, LocalNames.SharpMarkerApp );
    }

    private static DoctorReportReader? ExecutableReport( string release, string name )
    {
        var executable = ResolveEntrypoint( release, name );

        return executable is null ? null : new( new( executable, Arguments ) );
    }

    private static string? ResolveEntrypoint( string release, string name )
    {
        var candidate = Path.Combine( release, name );
        if ( !File.Exists( candidate ) )
        {
            return null;
        }

        var resolved = NativeFiles.ResolvePath( candidate );

        return resolved.StartsWith( release + Path.DirectorySeparatorChar, StringComparison.Ordinal ) ? resolved : null;
    }

    private static string[] Arguments => [ConfigTokens.CommandLineNames.Doctor, ConfigTokens.CommandLineNames.Json];

    /// <summary>The executable's report, or null when it did not finish, failed or wrote something other than this schema.</summary>
    public async Task<DoctorReport?> ReadAsync( CancellationToken stop )
    {
        var result = await (runner ?? new ProcessRunner( ))
            .RunAsync( command.Executable, command.Arguments, new( Deadline, OutputBytes, Lifetime: ChildLifetime.Owned ), cancellationToken: stop )
            .ConfigureAwait( false );

        return result.Success ? Parse( result.Text ) : null;
    }

    internal static DoctorReport? Parse( string json )
    {
        try
        {
            var report = JsonSerializer.Deserialize( json, DoctorJson.Default.DoctorReport );

            return report?.Schema == DoctorReport.CurrentSchema ? report : null;
        }
        catch ( JsonException )
        {
            return null;
        }
    }
}

file static class LocalNames
{
    internal const string SharpMarkerApp = "SharpMarker.App";

    internal const string SharpMarkerAppDll = "SharpMarker.App.dll";
}
