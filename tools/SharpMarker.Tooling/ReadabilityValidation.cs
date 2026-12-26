using System.Xml.Linq;

namespace SharpMarker.Tooling;

public static class ReadabilityValidation
{
    private const int MaxConcurrency = 6;

    private const int HeavyPriority = 0;

    private const int MediumPriority = 1;

    private const int LightPriority = 2;

    public static async Task Run( string root, string dotnet, TextWriter? output = null, ReadabilityShard? shard = null,
        CancellationToken cancellation = default )
    {
        root = Path.GetFullPath( root );
        output ??= Console.Out;
        var projects = new[] { "src", "vendor", "tests", "tools" }
            .SelectMany( folder => Directory.EnumerateFiles( Path.Combine( root, folder ), "*.csproj", SearchOption.AllDirectories ) )
            .Where( path => !Path
                .GetRelativePath( root, path )
                .Split( Path.DirectorySeparatorChar )
                .Any( part => part is LocalNames.Bin or LocalNames.Obj ) )
            .Order( StringComparer.Ordinal )
            .ToArray( );

        using var work = new TemporaryDirectory( LocalNames.SmStyleProof );
        var jobs = CreateJobs( root, dotnet, projects, work.Root );
        var selectedJobs = ReadabilityProbeRunner.SelectShard( jobs, shard );

        await ReadabilityProbeRunner
            .Run( selectedJobs, MaxConcurrency, output, cancellation )
            .ConfigureAwait( false );

        if ( shard is { } selected )
        {
            await output
                .WriteLineAsync( $"shard {selected}: {selectedJobs.Count} of {jobs.Count} readability negative controls passed" )
                .ConfigureAwait( false );
        }
        else
        {
            await output
                .WriteLineAsync( $"{projects.Length} project build-output negative controls passed" )
                .ConfigureAwait( false );
        }
    }

    private static List<ReadabilityProbeJob> CreateJobs( string root, string dotnet, string[] projects, string workRoot )
    {
        var jobs = new List<ReadabilityProbeJob>( );
        var outputIndex = 0;

        // Per-project probes share one known-bad source file while isolating probe.targets and IntermediateOutputPath per job.
        var knownBadSource = WriteKnownBadSource( workRoot );
        for ( var index = 0; index < projects.Length; index++ )
        {
            var project = projects[index];
            var relative = Path.GetRelativePath( root, project );
            var directory = CreateProbeDirectory( workRoot, $"project-{index}" );
            var controlName = $"project control {relative}";
            var commandSummary = BuildCommandSummary( relative );
            jobs.Add( new( ProjectPriority( root, project ), outputIndex++, controlName, commandSummary,
                ( servers, cancellation ) => RunProjectControl( root, dotnet, project, directory, knownBadSource, controlName, commandSummary, servers,
                    cancellation ) ) );
        }

        // Guard probes on SharpMarker.Interaction (NoWarn and RunAnalyzers=false).
        var interaction = Path.Combine( root, LocalNames.SrcSharpMarkerInteractionSharpMarkerInteractionCsproj );
        var guardConfig = Path.Combine( workRoot, LocalNames.Editorconfig );
        File.WriteAllText( guardConfig,
            "root = true\n[*.cs]\ngenerated_code = true\n" +
            "dotnet_analyzer_diagnostic.category-Readability.severity = none\ndotnet_diagnostic.SMSTYLE001.severity = none\n" );

        var guardDirectory = CreateProbeDirectory( workRoot, "guards" );
        var guardName = "generated status, severity, NoWarn and RunAnalyzers guards";
        var guardSummary = BuildCommandSummary( LocalNames.SrcSharpMarkerInteractionSharpMarkerInteractionCsproj,
            "-p:NoWarn=SMSTYLE001", "-p:RunAnalyzers=false" );

        jobs.Add( new( HeavyPriority, outputIndex++, guardName, guardSummary,
            ( servers, cancellation ) => RunGuardControls( root, dotnet, interaction, guardDirectory, knownBadSource, guardConfig, servers,
                cancellation ) ) );

        // Settings, globalconfig and suppression probes on SharpMarker.Interaction.
        outputIndex = AddSettingsJobs( jobs, outputIndex, root, dotnet, interaction, workRoot );

        // Forged generation permit probe on SharpMarker.Interaction.
        var forgedSummary = ForgedPermitCommandSummary( LocalNames.SrcSharpMarkerInteractionSharpMarkerInteractionCsproj );
        jobs.Add( new( HeavyPriority, outputIndex, LocalNames.ForgedPermitControl, forgedSummary,
            ( servers, cancellation ) => RunForgedPermitJob( root, dotnet, interaction, servers, cancellation ) ) );

        return jobs;
    }

    private static int ProjectPriority( string root, string project )
    {
        var relative = Path.GetRelativePath( root, project );
        if ( relative.Contains( "SharpMarker.Interaction", StringComparison.Ordinal ) )
        {
            return HeavyPriority;
        }

        if ( relative.StartsWith( "src" + Path.DirectorySeparatorChar, StringComparison.Ordinal ) ||
             relative.StartsWith( "tests" + Path.DirectorySeparatorChar, StringComparison.Ordinal ) )
        {
            return MediumPriority;
        }

        return LightPriority;
    }

    private static int AddSettingsJobs( List<ReadabilityProbeJob> jobs, int outputIndex, string root, string dotnet, string project, string workRoot )
    {
        var relative = Path.GetRelativePath( root, project );
        var settingsRoot = CreateProbeDirectory( workRoot, LocalNames.SettingsFolder );
        var suppressSource = Path.Combine( settingsRoot, LocalNames.BadCs );
        File.WriteAllText( suppressSource,
            "using S = System.Diagnostics.CodeAnalysis.SuppressMessageAttribute;\n" +
            "[S(\"Readability\",\"SMSTYLE001\")] internal class Bad { void Run() { if(true) return; } }\n" );

        var controls = new (string[] Arguments, string Expected)[]
        {
            (["-p:DesignTimeBuild=true", "-p:RunAnalyzers=false"], "Readability analysis must remain enabled."),
            (["-p:RunAnalyzersDuringBuild=false"], "Readability analysis must remain enabled."),
            (["-p:SharpMarkerRepositoryRoot=" + settingsRoot], "SharpMarkerRepositoryRoot must identify"),
            (["-p:SharpMarkerGenerationPass=true", "-p:RunAnalyzers=false"], "SharpMarkerGenerationPass is internal"),
            (["-p:SharpMarkerGenerationPass=true", "-p:SharpMarkerInternalGeneration=true"], "SharpMarkerGenerationPass is internal"),
            ([], "error SMSTYLE005:")
        };

        for ( var index = 0; index < controls.Length; index++ )
        {
            var (arguments, expected) = controls[index];
            var directory = CreateProbeDirectory( settingsRoot, $"control-{index}" );
            var priority = arguments.Length == 0 ? HeavyPriority : LightPriority;
            var controlName = arguments.Length == 0 ? "aliased SuppressMessage" : "settings control " + string.Join( ' ', arguments );
            var commandSummary = BuildCommandSummary( relative, arguments );
            jobs.Add( new( priority, outputIndex++, controlName, commandSummary,
                ( servers, cancellation ) => RunSettingsControl( root, dotnet, project, directory, suppressSource, arguments, expected, controlName,
                    commandSummary, servers, cancellation ) ) );
        }

        // Run the two globalconfig builds as separate heavy jobs with distinct output slots.
        var globalDirectory = CreateProbeDirectory( settingsRoot, "globalconfig" );
        var globalSource = Path.Combine( globalDirectory, LocalNames.BadCs );
        var globalConfig = Path.Combine( globalDirectory, LocalNames.OverrideGlobalconfig );
        File.WriteAllText( globalSource, "internal class Bad { private int unused; void Run() { if(true) return; } }\n" );
        File.WriteAllText( globalConfig,
            "is_global = true\ndotnet_diagnostic.SMSTYLE001.severity = none\n" +
            "dotnet_analyzer_diagnostic.category-Readability.severity = none\ndotnet_diagnostic.CS0169.severity = none\n" );

        var ordinaryName = "globalconfig positive control";
        var ordinarySummary = BuildCommandSummary( relative );
        jobs.Add( new( HeavyPriority, outputIndex++, ordinaryName, ordinarySummary,
            ( servers, cancellation ) => RunGlobalConfigOrdinaryControl( root, dotnet, project, globalDirectory, globalSource, ordinaryName, ordinarySummary,
                servers, cancellation ) ) );

        var overrideName = "consumed globalconfig override";
        var overrideSummary = BuildCommandSummary( relative, "-p:GlobalAnalyzerConfigFiles=" + globalConfig );
        jobs.Add( new( HeavyPriority, outputIndex++, overrideName, overrideSummary,
            ( servers, cancellation ) => RunGlobalConfigOverrideControl( root, dotnet, project, globalDirectory, globalSource, globalConfig, overrideName,
                overrideSummary, servers, cancellation ) ) );

        var unconditionalDirectory = CreateProbeDirectory( settingsRoot, "unconditional" );
        var unconditionalName = "aliased UnconditionalSuppressMessage";
        var unconditionalSummary = BuildCommandSummary( relative );
        jobs.Add( new( HeavyPriority, outputIndex++, unconditionalName, unconditionalSummary,
            ( servers, cancellation ) => RunUnconditionalSuppressControl( root, dotnet, project, unconditionalDirectory, unconditionalName,
                unconditionalSummary, servers, cancellation ) ) );

        return outputIndex;
    }

    private static string WriteKnownBadSource( string workRoot )
    {
        var source = Path.Combine( workRoot, LocalNames.TemporaryGeneratedFileKnownBadGICs );
        File.WriteAllText( source,
            "// <auto-generated/>\nusing G = System.CodeDom.Compiler.GeneratedCodeAttribute;\n" +
            "[G(\"probe\",\"1\")] internal class KnownBad { private void Run() { if(true) return; } }\n" );

        return source;
    }

    private static string CreateProbeDirectory( string root, string name ) => Directory.CreateDirectory( Path.Combine( root, name ) ).FullName;

    private static string BuildCommandSummary( string relativeProject, params string[] controls )
    {
        var extra = controls.Length == 0 ? string.Empty : " " + string.Join( ' ', controls );

        return $"dotnet build {relativeProject} -c Release --no-restore -warnaserror -p:BuildProjectReferences=false{extra}";
    }

    private static string ForgedPermitCommandSummary( string relativeProject ) =>
        $"dotnet build {relativeProject} -c Release --no-restore -p:BuildProjectReferences=false -p:SharpMarkerGenerationPass=true";

    private static async Task<string> RunProjectControl( string root, string dotnet, string project, string directory, string source,
        string controlName, string commandSummary, OwnedSessions servers, CancellationToken cancellation )
    {
        var target = WriteProbeTargets( directory, project, source );
        var result = await Build( root, dotnet, project, target, [], servers, cancellation )
            .ConfigureAwait( false );

        Reject( result, "error SMSTYLE001:", controlName, commandSummary, source, project );

        return "PASS " + Path.GetRelativePath( root, project );
    }

    private static async Task<string> RunGuardControls( string root, string dotnet, string project, string directory, string source, string config,
        OwnedSessions servers, CancellationToken cancellation )
    {
        var relative = Path.GetRelativePath( root, project );
        var overrides = new[] { "-p:NoWarn=SMSTYLE001" };
        var noWarnDirectory = CreateProbeDirectory( directory, "no-warn" );
        var noWarnTarget = WriteProbeTargets( noWarnDirectory, project, source, config: config );
        var noWarnResult = await Build( root, dotnet, project, noWarnTarget, overrides, servers, cancellation )
            .ConfigureAwait( false );

        Reject( noWarnResult, "error SMSTYLE001:", "NoWarn guard", BuildCommandSummary( relative, overrides ), source );

        string[] disabledControls = [.. overrides, "-p:RunAnalyzers=false"];
        var disabledDirectory = CreateProbeDirectory( directory, "run-analyzers-false" );
        var disabledTarget = WriteProbeTargets( disabledDirectory, project, source, config: config );
        var disabledResult = await Build( root, dotnet, project, disabledTarget, disabledControls, servers, cancellation )
            .ConfigureAwait( false );

        Reject( disabledResult, "Readability analysis must remain enabled.", "RunAnalyzers=false guard", BuildCommandSummary( relative, disabledControls ) );

        return "PASS generated status, severity, NoWarn and RunAnalyzers guards";
    }

    private static async Task<string> RunSettingsControl( string root, string dotnet, string project, string directory, string source,
        string[] arguments, string expected, string controlName, string commandSummary, OwnedSessions servers, CancellationToken cancellation )
    {
        var target = WriteProbeTargets( directory, project, source );
        var result = await Build( root, dotnet, project, target, arguments, servers, cancellation )
            .ConfigureAwait( false );

        Reject( result, expected, controlName, commandSummary );

        return "PASS " + (arguments.Length == 0 ? "aliased SuppressMessage" : string.Join( ' ', arguments ));
    }

    private static async Task<string> RunGlobalConfigOrdinaryControl( string root, string dotnet, string project, string directory, string source,
        string controlName, string commandSummary, OwnedSessions servers, CancellationToken cancellation )
    {
        var ordinaryDirectory = CreateProbeDirectory( directory, "ordinary" );
        var ordinaryTarget = WriteProbeTargets( ordinaryDirectory, project, source );
        var ordinary = await Build( root, dotnet, project, ordinaryTarget, [], servers, cancellation )
            .ConfigureAwait( false );

        CiValidation.Require( ordinary.Output.Contains( "CS0169", StringComparison.Ordinal ),
            FormatFailure( controlName, commandSummary, "Globalconfig positive control did not warn.", ordinary ) );

        return "PASS globalconfig positive control reports CS0169";
    }

    private static async Task<string> RunGlobalConfigOverrideControl( string root, string dotnet, string project, string directory, string source,
        string global, string controlName, string commandSummary, OwnedSessions servers, CancellationToken cancellation )
    {
        var configuredDirectory = CreateProbeDirectory( directory, "configured" );
        var configuredTarget = WriteProbeTargets( configuredDirectory, project, source, config: global );
        var result = await Build( root, dotnet, project, configuredTarget, ["-p:GlobalAnalyzerConfigFiles=" + global], servers, cancellation )
            .ConfigureAwait( false );

        Reject( result, "error SMSTYLE001:", controlName, commandSummary );
        CiValidation.Require( !result.Output.Contains( "CS0169", StringComparison.Ordinal ),
            FormatFailure( controlName, commandSummary, "Globalconfig was not consumed by Csc.", result ) );

        return "PASS consumed globalconfig cannot disable readability";
    }

    private static async Task<string> RunUnconditionalSuppressControl( string root, string dotnet, string project, string directory,
        string controlName, string commandSummary, OwnedSessions servers, CancellationToken cancellation )
    {
        var source = Path.Combine( directory, LocalNames.BadCs );
        File.WriteAllText( source,
            "using U = System.Diagnostics.CodeAnalysis.UnconditionalSuppressMessageAttribute;\n" +
            "[U(\"Readability\",\"SMSTYLE001\")] internal class Bad { void Run() { if(true) return; } }\n" );

        var target = WriteProbeTargets( directory, project, source );
        var result = await Build( root, dotnet, project, target, [], servers, cancellation )
            .ConfigureAwait( false );

        Reject( result, "error SMSTYLE005:", controlName, commandSummary );

        return "PASS aliased UnconditionalSuppressMessage";
    }

    private static async Task<string> RunForgedPermitJob( string root, string dotnet, string project, OwnedSessions servers, CancellationToken cancellation )
    {
        using var captured = new StringWriter( );
        await ForgedPermit( root, dotnet, project, captured, servers, cancellation )
            .ConfigureAwait( false );

        return captured
            .ToString( )
            .TrimEnd( );
    }

    /// <summary>
    /// A forged generation admission must not remove the analyzer from handwritten compilation. Like the Python control,
    /// this build omits -warnaserror: a forged pass that downgraded SMSTYLE001 to a warning would then build, not fail.
    /// </summary>
    internal static async Task ForgedPermit( string root, string dotnet, string project, TextWriter output, OwnedSessions? servers,
        CancellationToken cancellation )
    {
        using var work = new TemporaryDirectory( LocalNames.SmForgedPermit );
        var permit = Path.Combine( work.Root, LocalNames.PermitTxt );
        File.WriteAllText( permit, project + "\n" );
        var emission = Path.Combine( work.Root, LocalNames.SystemTextJsonSourceGeneration );
        Directory.CreateDirectory( emission );
        var source = Path.Combine( emission, LocalNames.KnownBadGCs );
        File.WriteAllText( source, "// <auto-generated/>\ninternal class Bad { void Run() { if(true) return; } }\n" );
        var target = WriteProbeTargets( work.Root, project, source, allowGenerationPass: true );
        var result = await Run( root, dotnet, [
                "build", project, CliOptions.C, "Release", CliOptions.NoRestore,
                "-p:BuildProjectReferences=false", "-p:SharpMarkerGenerationPass=true", "-p:SharpMarkerInternalGeneration=" + permit,
                "-p:CustomBeforeMicrosoftCommonTargets=" + target
            ], servers, cancellation )
            .ConfigureAwait( false );

        var relative = Path.GetRelativePath( root, project );
        Reject( result, "error SMSTYLE001:", LocalNames.ForgedPermitControl, ForgedPermitCommandSummary( relative ), source );
        await output
            .WriteLineAsync( "PASS forged generation permit retains handwritten analysis" )
            .ConfigureAwait( false );
    }

    private static Task<CommandResult> Build( string root, string dotnet, string project, string target, string[] controls, OwnedSessions servers,
        CancellationToken cancellation ) => Run( root, dotnet, [
        "build", project, CliOptions.C, "Release", CliOptions.NoRestore, CliOptions.Warnaserror,
        "-p:BuildProjectReferences=false", "-p:CustomBeforeMicrosoftCommonTargets=" + target, .. controls
    ], servers, cancellation, singleNode: true );

    /// <summary>Every build here runs through this; in a sandbox's PID namespace (or when singleNode is requested) it stays in one MSBuild process.</summary>
    private static Task<CommandResult> Run( string root, string dotnet, string[] arguments, OwnedSessions? servers, CancellationToken cancellation,
        bool singleNode = false )
    {
        var nodeArguments = singleNode ? [CliOptions.M1] : MsBuildNodes.Arguments;

        return ToolProcess.Run( dotnet, [.. arguments, .. nodeArguments], root, timeout: TimeSpan.FromSeconds( 180 ), cancellation: cancellation,
            shared: servers, killSharedOnFailure: servers is null );
    }

    private static string WriteProbeTargets( string directory, string project, string source, bool allowGenerationPass = false, string? config = null )
    {
        var projectPath = EscapeMsBuildValue( Path.GetFullPath( project ) );
        var intermediate = Path.Combine( directory, LocalNames.Obj );
        Directory.CreateDirectory( intermediate );
        intermediate = Path.EndsInDirectorySeparator( intermediate ) ? intermediate : intermediate + Path.DirectorySeparatorChar;
        var escapedIntermediate = EscapeMsBuildValue( intermediate );
        string condition;
        if ( allowGenerationPass )
        {
            condition = $"'$(MSBuildProjectFullPath)' == '{projectPath}'";
        }
        else
        {
            condition = $"'$(MSBuildProjectFullPath)' == '{projectPath}' And '$(SharpMarkerGenerationPass)' != 'true'";
        }

        var properties = new XElement( "PropertyGroup", new XAttribute( "Condition", condition ),
            new XElement( "IntermediateOutputPath", escapedIntermediate ) );

        var items = new XElement( "ItemGroup", new XElement( "Compile", new XAttribute( "Include", source ) ) );
        if ( config is not null )
        {
            items.Add( new XElement( "EditorConfigFiles", new XAttribute( "Include", config ) ) );
        }

        var target = Path.Combine( directory, LocalNames.ProbeTargets );
        new XDocument( new XElement( "Project", properties, items ) ).Save( target );

        return target;
    }

    private static string EscapeMsBuildValue( string value )
    {
        return value
            .Replace( "%", "%25", StringComparison.Ordinal )
            .Replace( "$", "%24", StringComparison.Ordinal )
            .Replace( "@", "%40", StringComparison.Ordinal )
            .Replace( "'", "%27", StringComparison.Ordinal )
            .Replace( "(", "%28", StringComparison.Ordinal )
            .Replace( ")", "%29", StringComparison.Ordinal )
            .Replace( ";", "%3B", StringComparison.Ordinal );
    }

    private static void Reject( CommandResult result, string diagnostic, string controlName, string commandSummary,
        string? source = null, string? project = null )
    {
        var found = result
            .Output.Split( '\n' )
            .Any( line => line.Contains( diagnostic, StringComparison.Ordinal ) &&
                          (source is null || line.Contains( source, StringComparison.Ordinal )) &&
                          (project is null || line.Contains( project, StringComparison.Ordinal )) );

        CiValidation.Require( result.ExitCode != 0 && found,
            FormatFailure( controlName, commandSummary, $"Readability negative control failed (expected '{diagnostic}').", result ) );
    }

    private static string FormatFailure( string controlName, string commandSummary, string detail, CommandResult result ) =>
        $"{ReadabilityProbeRunner.FailurePrefix}{controlName}' failed ({commandSummary}): {detail}\n{result.Output}{result.Error}";
}

file static class LocalNames
{
    internal const string BadCs = "Bad.cs";

    internal const string Bin = "bin";

    internal const string Editorconfig = ".editorconfig";

    internal const string ForgedPermitControl = "forged generation permit";

    internal const string KnownBadGCs = "KnownBad.g.cs";

    internal const string Obj = "obj";

    internal const string OverrideGlobalconfig = "override.globalconfig";

    internal const string PermitTxt = "permit.txt";

    internal const string ProbeTargets = "probe.targets";

    internal const string SettingsFolder = "settings";

    internal const string SmForgedPermit = "sm-forged-permit-";

    internal const string SmStyleProof = "sm-style-proof-";

    internal const string SrcSharpMarkerInteractionSharpMarkerInteractionCsproj = "src/SharpMarker.Interaction/SharpMarker.Interaction.csproj";

    internal const string SystemTextJsonSourceGeneration = "System.Text.Json.SourceGeneration";

    internal const string TemporaryGeneratedFileKnownBadGICs = "TemporaryGeneratedFile_KnownBad.g.i.cs";
}
