using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

public static class MeasurementProvenance
{
    public static async Task<string> Revision( string root, CancellationToken cancellation = default )
    {
        var revision = (await Git( root, [ProtocolNames.RevParse, "HEAD"], cancellation )
            .ConfigureAwait( false )).Trim( );

        if ( !Regex.IsMatch( revision, RegexPatterns.Value09aF40 ) )
        {
            throw new InvalidDataException( "The checkout must have a full Git revision." );
        }

        return revision;
    }

    public static async Task RequireClean( string root, CancellationToken cancellation = default )
    {
        var status = await Git( root, ["status", CliOptions.Porcelain, "--untracked-files=normal"], cancellation )
            .ConfigureAwait( false );

        if ( !string.IsNullOrWhiteSpace( status ) )
        {
            throw new ArgumentException( "Physical evidence requires a clean committed checkout; commit changes before preparation or measurement." );
        }
    }

    /// <summary>Owner evidence must come from a tool built at the measured checkout's revision.</summary>
    public static async Task RequireToolRevision( string root, string? tool, CancellationToken cancellation = default )
    {
        if ( tool is null )
        {
            throw new ArgumentException( "smtool has no embedded source revision; rebuild it from a Git checkout." );
        }

        var head = await Revision( root, cancellation )
            .ConfigureAwait( false );

        if ( head != tool )
        {
            throw new ArgumentException( $"smtool was built from {tool}, but the checkout is at {head}; rebuild smtool from this checkout first." );
        }
    }

    public static async Task<JsonObject> BinaryIdentity( string binary, string revision, CancellationToken cancellation = default )
    {
        var result = await ToolProcess
            .Run( Path.GetFullPath( binary ), [CliOptions.Version], environment: new Dictionary<string, string> { [PropertyNames.PATH] = "/usr/bin:/bin" },
                timeout: TimeSpan.FromSeconds( 10 ), cancellation: cancellation )
            .ConfigureAwait( false );

        var version = result.Output.Trim( );
        var match = Regex.Match( version, LocalNames.SharpMarkerS09aF40 );
        if ( result.ExitCode != 0 || !match.Success || match.Groups[1].Value != revision )
        {
            throw new ArgumentException( "Binary revision does not match the full checkout revision; rebuild without --app." );
        }

        return new( ) { [ProtocolNames.BinaryVersion] = version, [ProtocolNames.BinarySourceCommit] = revision };
    }

    public static void RequireMeasurementBinary( string binary )
    {
        foreach ( var marker in CiValidation.Markers.Take( 3 ) )
        {
            if ( !CiValidation.ContainsChannel( binary, marker ) )
            {
                throw new ArgumentException( "Use a diagnostics measurement binary with input, cadence and seed channels; rebuild without --app." );
            }
        }
    }

    public static async Task<JsonObject> Metadata( string root, string binary, CancellationToken cancellation = default )
    {
        var revision = await Revision( root, cancellation )
            .ConfigureAwait( false );

        var result = await BinaryIdentity( binary, revision, cancellation )
            .ConfigureAwait( false );

        result[ProtocolNames.RewriteCommit] = revision;
        result[ProtocolNames.BinarySha256] = HashFile( binary );
        var diff = await Git( root, [LocalNames.NoPager, "diff", LocalNames.NoExtDiff, "HEAD"], cancellation )
            .ConfigureAwait( false );

        result[ProtocolNames.WorkingTreeDiffSha256] = HashBytes( Encoding.UTF8.GetBytes( diff ) );
        var untracked = await Git( root, [LocalNames.LsFiles, LocalNames.Others, LocalNames.ExcludeStandard, LocalNames.Z], cancellation )
            .ConfigureAwait( false );

        using var source = IncrementalHash.CreateHash( HashAlgorithmName.SHA256 );
        foreach ( var name in untracked
                     .Split( '\0', StringSplitOptions.RemoveEmptyEntries )
                     .Order( StringComparer.Ordinal ) )
        {
            source.AppendData( Encoding.UTF8.GetBytes( name + "\0" ) );
            source.AppendData( await File
                .ReadAllBytesAsync( Path.Combine( root, name ), cancellation )
                .ConfigureAwait( false ) );
        }

        result[LocalNames.UntrackedFilesSha256] = Convert.ToHexStringLower( source.GetHashAndReset( ) );
        result[ProtocolNames.MeasurementHarnessSha256] = HarnessHashes( root );
        result[ProtocolNames.SmtoolRevision] = ToolRevision.Current;
        result[LocalNames.SourceStatus] = "working tree based on the recorded commit; binary hash identifies measured build";
        result[ProtocolNames.RenderTiming] = "Snapshot preparation + CPU rendering + flush, excluding Wayland submission";
        result[ProtocolNames.MachineBefore] = MachinePressure.Sample( );

        return result;
    }

    /// <summary>Source hashes of the harness in the checkout; the tool itself is identified by <see cref="ToolRevision"/>.</summary>
    public static JsonObject HarnessHashes( string root )
    {
        var harness = new JsonObject( );
        foreach ( var folder in new[] { LocalNames.ToolsSharpMarkerTooling, LocalNames.ToolsSharpMarkerTool } )
        {
            foreach ( var file in Directory
                         .EnumerateFiles( Path.Combine( root, folder ), "*.cs" )
                         .Order( StringComparer.Ordinal ) )
            {
                harness[Path.GetRelativePath( root, file )] = HashFile( file );
            }
        }

        harness[PathNames.ToolsVptrC] = HashFile( Path.Combine( root, PathNames.ToolsVptrC ) );

        return harness;
    }

    public static string HashFile( string path )
    {
        using var stream = File.OpenRead( path );

        return Convert.ToHexStringLower( SHA256.HashData( stream ) );
    }

    private static string HashBytes( ReadOnlySpan<byte> bytes ) => Convert.ToHexStringLower( SHA256.HashData( bytes ) );

    private static async Task<string> Git( string root, IEnumerable<string> arguments, CancellationToken cancellation )
    {
        var result = await ToolProcess
            .Run( PathNames.Git, arguments, root, cancellation: cancellation )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( "Git provenance check failed: " + result.Error );
        }

        return result.Output;
    }
}

file static class LocalNames
{
    internal const string ExcludeStandard = "--exclude-standard";

    internal const string LsFiles = "ls-files";

    internal const string NoExtDiff = "--no-ext-diff";

    internal const string NoPager = "--no-pager";

    internal const string Others = "--others";

    internal const string SharpMarkerS09aF40 = "^Wayscriber \\S+\\+([0-9a-f]{40})$";

    internal const string SourceStatus = "source_status";

    internal const string ToolsSharpMarkerTool = "tools/SharpMarker.Tool";

    internal const string ToolsSharpMarkerTooling = "tools/SharpMarker.Tooling";

    internal const string UntrackedFilesSha256 = "untracked_files_sha256";

    internal const string Z = "-z";
}
