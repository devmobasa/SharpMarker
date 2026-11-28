using System.Text.Json.Nodes;

namespace SharpMarker.Tooling;

/// <summary>Builds or copies pinned harness binaries without opening a compositor connection.</summary>
public static class HarnessPreparation
{
    public static async Task<PreparedMeasurement> Measurement( string root, string output, string dotnet, int runs, bool finishedToolbar,
        CommandArguments options, CancellationToken cancellation )
    {
        NewDirectory( output );
        var binary = Path.Combine( output, PathNames.Native, PathNames.SharpMarkerApp );
        var probe = Path.Combine( output, PathNames.Probe, PathNames.SharpMarkerOverlayProbeDll );
        var revision = await MeasurementProvenance
            .Revision( root, cancellation )
            .ConfigureAwait( false );

        if ( options.Optional( CliOptions.App ) is { } supplied )
        {
            await MeasurementProvenance
                .BinaryIdentity( supplied, revision, cancellation )
                .ConfigureAwait( false );

            MeasurementProvenance.RequireMeasurementBinary( supplied );
            CopyBundle( supplied, binary );
        }
        else
        {
            await Publish( root, dotnet, ProtocolNames.SrcSharpMarkerAppSharpMarkerAppCsproj, Path.GetDirectoryName( binary )!, native: true, diagnostics: true,
                    cancellation )
                .ConfigureAwait( false );
        }

        if ( options.Optional( CliOptions.Probe ) is { } suppliedProbe )
        {
            CopyBundle( suppliedProbe, probe );
        }
        else
        {
            await Publish( root, dotnet, LocalNames.ToolsSharpMarkerOverlayProbeSharpMarkerOverlayProbeCsproj, Path.GetDirectoryName( probe )!, native: false,
                    diagnostics: false, cancellation )
                .ConfigureAwait( false );
        }

        var pointer = Path.Combine( output, PathNames.Input, PathNames.Vptr );
        if ( options.Optional( CliOptions.Pointer ) is { } suppliedPointer )
        {
            Copy( suppliedPointer, pointer );
        }
        else
        {
            pointer = await HelperBuilder
                .Build( root, Path.Combine( output, PathNames.Input ), HelperKind.Pointer, cancellation )
                .ConfigureAwait( false );
        }

        var metadata = await MeasurementProvenance
            .Metadata( root, binary, cancellation )
            .ConfigureAwait( false );

        metadata[ProtocolNames.FinishedToolbar] = finishedToolbar;
        metadata[ProtocolNames.RunsPerScene] = runs;
        metadata[ProtocolNames.PointerSha256] = MeasurementProvenance.HashFile( pointer );
        metadata[ProtocolNames.ProbeSha256] = MeasurementProvenance.HashFile( probe );
        metadata[ProtocolNames.ProbeBundleSha256] = BundleHashes( probe );
        metadata[ProtocolNames.NativeBundleSha256] = BundleHashes( binary );
        await PhysicalMeasurement
            .WriteReceipt( Path.Combine( output, PathNames.BuildJson ), metadata, cancellation )
            .ConfigureAwait( false );

        return new( binary, pointer, probe, metadata, new JsonArray( ) );
    }

    public static async Task Publish( string root, string dotnet, string project, string output, bool native, bool diagnostics, CancellationToken cancellation )
    {
        var arguments = new List<string>
        {
            "publish",
            project,
            CliOptions.C,
            "Release",
            CliOptions.DisableBuildServers,
            CliOptions.Warnaserror,
            "-p:SharpMarkerDiagnostics=" + (diagnostics ? "true" : "false"),
            CliOptions.O,
            output
        };

        if ( project.StartsWith( LocalNames.Src, StringComparison.Ordinal ) )
        {
            arguments.AddRange( [LocalNames.R, LocalNames.LinuxX64, LocalNames.SelfContained, "true", "-p:PublishAot=" + (native ? "true" : "false")] );
        }

        arguments.AddRange( MsBuildNodes.Arguments );
        Console.WriteLine( "Preparing " + Path.GetFileNameWithoutExtension( project ) + "; package restore may use the network." );
        var result = await ToolProcess
            .Run( dotnet, arguments, root, timeout: TimeSpan.FromSeconds( 900 ), cancellation: cancellation )
            .ConfigureAwait( false );

        if ( result.ExitCode != 0 )
        {
            throw new IOException( "Harness build failed: " + result.Error + result.Output );
        }
    }

    internal static void NewDirectory( string path )
    {
        if ( Directory.Exists( path ) || File.Exists( path ) )
        {
            throw new ArgumentException( "Use a new output directory; earlier evidence is never overwritten." );
        }

        Directory.CreateDirectory( path );
        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
        }
    }

    internal static void Copy( string source, string destination )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( destination )! );
        File.Copy( source, destination, overwrite: false );
        if ( OperatingSystem.IsLinux( ) )
        {
            File.SetUnixFileMode( destination, File.GetUnixFileMode( source ) );
        }
    }

    internal static void CopyBundle( string source, string destination )
    {
        var folder = Path.GetDirectoryName( Path.GetFullPath( source ) )!;
        foreach ( var file in Directory.EnumerateFiles( folder ) )
        {
            Copy( file,
                Path.Combine( Path.GetDirectoryName( destination )!,
                    Path.GetFileName( file ) == Path.GetFileName( source ) ? Path.GetFileName( destination ) : Path.GetFileName( file ) ) );
        }
    }

    internal static JsonObject BundleHashes( string binary )
    {
        var result = new JsonObject( );
        foreach ( var file in Directory
                     .EnumerateFiles( Path.GetDirectoryName( binary )! )
                     .Order( StringComparer.Ordinal ) )
        {
            if ( !LinuxFiles.Read( file )
                    .Regular )
            {
                throw new ArgumentException( "Prepared binaries must have regular, nonsymlink bundle files." );
            }

            result[Path.GetFileName( file )] = MeasurementProvenance.HashFile( file );
        }

        return result;
    }
}

file static class LocalNames
{
    internal const string LinuxX64 = "linux-x64";

    internal const string R = "-r";

    internal const string SelfContained = "--self-contained";

    internal const string Src = "src/";

    internal const string ToolsSharpMarkerOverlayProbeSharpMarkerOverlayProbeCsproj = "tools/SharpMarker.OverlayProbe/SharpMarker.OverlayProbe.csproj";
}
