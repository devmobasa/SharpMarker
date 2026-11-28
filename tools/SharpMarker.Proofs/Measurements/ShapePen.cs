using System.Collections;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using SharpMarker.Proofs.Validation;
using SharpMarker.Tooling;
using ToolingTokens = global::SharpMarker.Tooling;

namespace SharpMarker.Proofs.Measurements;

/// <summary>
/// Shape recognition measured with BenchmarkDotNet, outside the application's dependency graph: a throwaway console project
/// references the built Release assemblies and runs <c>tools/shape-pen-benchmark/Program.cs</c>, each benchmark in its own process.
/// BenchmarkDotNet's JSON reports go to the output folder with provenance.json.
/// </summary>
internal static class ShapePen
{
    internal const string JobOption = "--job";

    internal const string FilterOption = "--filter";

    internal const string AssembliesOption = "--assemblies";

    internal const string IterationsOption = "--iterations";

    internal static readonly Proof Proof = new( ProofGroups.Measure, ProtocolNames.ShapePen,
        "BenchmarkDotNet recognition benchmarks against built Release assemblies (--job Dry|Short|Default, --filter A,B).", [],
        [JobOption, FilterOption, AssembliesOption, IterationsOption], [], Run );

    private static readonly string[] Jobs = ["Dry", "Short", "Default"];

    private static readonly string[] Libraries = ["Domain", "Config", "Interaction"];

    private static async Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        var job = options.Arguments.Optional( JobOption ) ?? "Default";
        if ( !Jobs.Contains( job, StringComparer.Ordinal ) )
        {
            throw new ArgumentException( JobOption + " takes Dry, Short or Default" );
        }

        var filters = (options.Arguments.Optional( FilterOption ) ?? "*").Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );
        var iterations = Measurement.Count( options, IterationsOption, 30 );
        var assemblies = options.PathOption( AssembliesOption );
        var log = Path.Combine( options.Output, LocalNames.BenchmarkLog );
        await File
            .WriteAllTextAsync( log, "", cancellation )
            .ConfigureAwait( false );

        var environment = Environment
            .GetEnvironmentVariables( )
            .Cast<DictionaryEntry>( )
            .ToDictionary( entry => ( string ) entry.Key, entry => ( string ) entry.Value!, StringComparer.Ordinal );

        environment[ToolingTokens.PropertyNames.PATH] = Path.GetDirectoryName( Resolve( options.Dotnet, environment[ToolingTokens.PropertyNames.PATH] ) ) +
                                                        ":" +
                                                        environment[ToolingTokens.PropertyNames.PATH];

        using var folder = new TemporaryDirectory( LocalNames.SmRecognitionBenchmark );

        async Task Dotnet( TimeSpan timeout, params string[] arguments )
        {
            var result = await ToolProcess
                .Run( options.Dotnet, arguments, folder.Root, environment, timeout, cancellation )
                .ConfigureAwait( false );

            await File
                .AppendAllTextAsync( log, result.Output + result.Error, cancellation )
                .ConfigureAwait( false );

            Proof.Require( result.ExitCode == 0, $"dotnet {arguments[0]} failed ({result.ExitCode}); see {log}" );
        }

        File.Copy( Path.Combine( options.Root, LocalNames.GlobalJson ), Path.Combine( folder.Root, LocalNames.GlobalJson ) );
        await Dotnet( TimeSpan.FromMinutes( 5 ), "new", "console", LocalNames.Framework, LocalNames.Net110, ToolingTokens.CliOptions.NoRestore )
            .ConfigureAwait( false );

        await Dotnet( TimeSpan.FromMinutes( 5 ), "add", "package", "BenchmarkDotNet", CliOptions.Version, LocalNames.BenchmarkDotNetVersion )
            .ConfigureAwait( false );

        var project = Directory
            .EnumerateFiles( folder.Root, "*.csproj" )
            .Single( );

        var document = XDocument.Load( project );
        var hashes = Reference( folder.Root, assemblies ?? options.Root, assemblies is null );
        File.Copy( Path.Combine( options.Root, LocalNames.ToolsShapePenBenchmarkProgramCs ), Path.Combine( folder.Root, LocalNames.ProgramCs ),
            overwrite: true );

        await Dotnet( TimeSpan.FromMinutes( 10 ), [
                "build", CliOptions.C, "Release", ToolingTokens.CliOptions.DisableBuildServers, "-p:UseSharedCompilation=false",
                .. ToolingTokens.MsBuildNodes.Arguments
            ] )
            .ConfigureAwait( false );

        string[] tuning = job == LocalNames.Dry
            ? []
            :
            [
                LocalNames.IterationCount, iterations.ToString( System.Globalization.CultureInfo.InvariantCulture ),
                LocalNames.WarmupCount, "5", LocalNames.IterationTime, "100", LocalNames.Outliers, "DontRemove"
            ];

        await Dotnet( TimeSpan.FromHours( 2 ), [
                "run", CliOptions.C, "Release", LocalNames.NoBuild, "--", LocalNames.Filter, .. filters, LocalNames.Job, job, LocalNames.Artifacts,
                options.Output, LocalNames.Exporters, "json", .. tuning
            ] )
            .ConfigureAwait( false );

        RequireStatistics( options.Output, log );

        var runtime = await ToolProcess
            .Run( options.Dotnet, [CliOptions.Version], folder.Root, environment, cancellation: cancellation )
            .ConfigureAwait( false );

        var provenance = new JsonObject
        {
            [LocalNames.PropertyNamesJob] = job,
            [ToolingTokens.PropertyNames.Points] = new JsonObject { [LocalNames.Ordinary] = 2000, [LocalNames.LongInk] = 20000 },
            [PropertyNames.Iterations] = iterations,
            [LocalNames.Filters] = new JsonArray( [.. filters.Select( filter => JsonValue.Create( filter ) )] ),
            [LocalNames.Packages] = new JsonArray( [
                .. document
                    .Descendants( "PackageReference" )
                    .Select( Package )
            ] ),
            [LocalNames.AssemblySha256] = hashes,
            [LocalNames.Runtime] = runtime.Output.Trim( )
        };

        OverlayValidation.Write( Path.Combine( options.Output, LocalNames.ProvenanceJson ), provenance );
        Console.WriteLine( "Results: " + options.Output );

        return provenance
            .DeepClone( )
            .AsObject( );
    }

    /// <summary>
    /// Copies the measured assemblies beside the project and returns their hashes. Directory.Build.props references them, so the
    /// benchmark projects that BenchmarkDotNet generates below this folder compile against them too.
    /// </summary>
    private static JsonObject Reference( string folder, string source, bool checkout )
    {
        var group = new XElement( "ItemGroup" );
        var hashes = new JsonObject( );
        foreach ( var name in Libraries )
        {
            var file = $"SharpMarker.{name}.dll";
            var binary = checkout ? Path.Combine( source, $"src/SharpMarker.{name}/bin/Release/net11.0", file ) : Path.Combine( source, file );
            File.Copy( binary, Path.Combine( folder, file ) );
            hashes[file] = MeasurementProvenance.HashFile( binary );
            var hintPath = new XElement( "HintPath", LocalNames.ThisFileDirectory + file );
            group.Add( new XElement( "Reference", new XAttribute( "Include", LocalNames.SharpMarker + name ), hintPath ) );
        }

        new XDocument( new XElement( "Project", group ) ).Save( Path.Combine( folder, LocalNames.DirectoryBuildProps ) );

        return hashes;
    }

    /// <summary>
    /// Fails the measurement unless BenchmarkDotNet reported statistics for every benchmark: it still exits with 0 when a benchmark
    /// fails to build or run.
    /// </summary>
    internal static void RequireStatistics( string output, string log )
    {
        var results = Path.Combine( output, LocalNames.Results );
        Proof.Require( Directory.Exists( results ), $"BenchmarkDotNet wrote no results; see {log}" );

        var benchmarks = Directory
            .EnumerateFiles( results, LocalNames.FullReportPattern )
            .SelectMany( ReportedBenchmarks )
            .ToArray( );

        Proof.Require( benchmarks.Length > 0 && benchmarks.All( HasStatistics ), $"BenchmarkDotNet has no statistics for some benchmarks; see {log}" );
    }

    private static JsonArray ReportedBenchmarks( string report ) =>
        JsonNode
            .Parse( File.ReadAllText( report ) )![LocalNames.Benchmarks]!
            .AsArray( );

    private static bool HasStatistics( JsonNode? benchmark ) => benchmark?[LocalNames.Statistics] is JsonObject;

    private static JsonObject Package( XElement reference ) =>
        new( reference
            .Attributes( )
            .Select( attribute => KeyValuePair.Create( attribute.Name.LocalName, ( JsonNode? ) attribute.Value ) ) );

    /// <summary>The dotnet executable as a shell would find it, with symbolic links resolved, so its folder can lead PATH.</summary>
    private static string Resolve( string dotnet, string path )
    {
        var found = dotnet.Contains( '/', StringComparison.Ordinal )
            ? dotnet
            : path
                  .Split( ':', StringSplitOptions.RemoveEmptyEntries )
                  .Select( folder => Path.Combine( folder, dotnet ) )
                  .FirstOrDefault( File.Exists ) ??
              dotnet;

        var full = Path.GetFullPath( found );

        return new FileInfo( full ).ResolveLinkTarget( returnFinalTarget: true )
                   ?.FullName ??
               full;
    }
}

file static class LocalNames
{
    internal const string Artifacts = "--artifacts";

    internal const string AssemblySha256 = "assembly_sha256";

    // 0.16 is the first release whose generated benchmark projects target .NET 11; earlier ones needed the in-process toolchain.
    internal const string BenchmarkDotNetVersion = "0.16.0-preview.2";

    internal const string BenchmarkLog = "benchmark.log";

    internal const string Benchmarks = "Benchmarks";

    internal const string DirectoryBuildProps = "Directory.Build.props";

    internal const string Dry = "Dry";

    internal const string Exporters = "--exporters";

    internal const string Filter = "--filter";

    internal const string Filters = "filters";

    internal const string Framework = "--framework";

    internal const string FullReportPattern = "*-report-full-compressed.json";

    internal const string GlobalJson = "global.json";

    internal const string IterationCount = "--iterationCount";

    internal const string IterationTime = "--iterationTime";

    internal const string Job = "--job";

    internal const string LongInk = "LongInk";

    internal const string Net110 = "net11.0";

    internal const string NoBuild = "--no-build";

    internal const string Ordinary = "ordinary";

    internal const string Outliers = "--outliers";

    internal const string Packages = "packages";

    internal const string ProgramCs = "Program.cs";

    internal const string PropertyNamesJob = "job";

    internal const string ProvenanceJson = "provenance.json";

    internal const string Results = "results";

    internal const string Runtime = "runtime";

    internal const string SharpMarker = "SharpMarker.";

    internal const string SmRecognitionBenchmark = "sm-recognition-benchmark-";

    internal const string Statistics = "Statistics";

    internal const string ThisFileDirectory = "$(MSBuildThisFileDirectory)";

    internal const string ToolsShapePenBenchmarkProgramCs = "tools/shape-pen-benchmark/Program.cs";

    internal const string WarmupCount = "--warmupCount";
}
