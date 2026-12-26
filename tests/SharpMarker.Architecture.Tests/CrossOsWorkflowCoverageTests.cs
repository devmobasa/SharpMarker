namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Keeps the sharded <c>macos</c> and <c>windows-lane</c> matrices in <c>.github/workflows/validate.yml</c> aligned with the solution's
/// test assemblies, Configurator and Layout class filters, runner concurrency caps and once-per-OS known-failure and bundle checks.
/// </summary>
public sealed class CrossOsWorkflowCoverageTests
{
    private static readonly HashSet<string> CrossOsExcludedAssemblies = new( StringComparer.Ordinal )
    {
        "SharpMarker.App.Tests",
        "SharpMarker.Platform.Tests",
        "SharpMarker.Architecture.Tests"
    };

    [Theory]
    [InlineData( LocalNames.MacJob )]
    [InlineData( LocalNames.WindowsLaneJob )]
    public void CrossOsMatrixPartitionsAllSolutionTestAssembliesAndConfiguratorClasses( string jobName )
    {
        var root = ProjectModel.RepositoryRoot( );
        var allAssemblies = SolutionTestAssemblies( root );
        var expectedCrossOs = allAssemblies
            .Except( CrossOsExcludedAssemblies, StringComparer.Ordinal )
            .ToHashSet( StringComparer.Ordinal );

        var jobLines = ValidateWorkflowCoverageTests.JobLines( ValidateWorkflowCoverageTests.WorkflowLines( root ), jobName );
        var legs = ParseCrossOsLegs( jobLines );

        Assert.NotEmpty( legs );
        AssertUniqueShardNames( jobName, legs );

        foreach ( var leg in legs )
        {
            AssertLegPartitionAndBuildCoverage( jobName, leg, allAssemblies );
        }

        AssertCrossOsUnionAndUniqueness( jobName, legs, expectedCrossOs );
        AssertConfiguratorClassCoverage( root, jobName, legs );
        AssertLayoutClassCoverage( root, jobName, legs );
        AssertKnownFailureRunsOnceOnFullSolutionLeg( jobName, legs );
        AssertArtifactNamesIncludeShard( jobName, jobLines );
    }

    [Fact]
    public void MacOsMatrixRespectsRunnerConcurrencyCapAndRunsBundleOnce( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var jobLines = ValidateWorkflowCoverageTests.JobLines( ValidateWorkflowCoverageTests.WorkflowLines( root ), LocalNames.MacJob );
        var legs = ParseCrossOsLegs( jobLines );

        Assert.True( legs.Length <= LocalNames.MaxMacOsLegs,
            $"macos has {legs.Length} matrix legs, exceeding the {LocalNames.MaxMacOsLegs}-leg cap for hosted macOS concurrency." );

        var bundleLeg = Assert.Single( legs, leg => leg.RunBundle );

        Assert.Contains( LocalNames.ToolProject, bundleLeg.BuildTargets );
    }

    [Fact]
    public void WindowsLaneKeepsSingleNodeTestExecutionForDispatcherSafety( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var jobLines = ValidateWorkflowCoverageTests.JobLines( ValidateWorkflowCoverageTests.WorkflowLines( root ), LocalNames.WindowsLaneJob );
        var text = string.Join( '\n', jobLines );

        Assert.Contains( LocalNames.SingleNodeFlag, text, StringComparison.Ordinal );
    }

    private static HashSet<string> SolutionTestAssemblies( string root ) => ValidateWorkflowCoverageTests
        .SolutionTestProjects( root )
        .Select( project => Path.GetFileName( project ) )
        .ToHashSet( StringComparer.Ordinal );

    private static void AssertUniqueShardNames( string jobName, CrossOsLeg[] legs )
    {
        var duplicates = legs
            .GroupBy( leg => leg.Shard, StringComparer.Ordinal )
            .Where( group => group.Count( ) > 1 )
            .Select( group => group.Key )
            .ToArray( );

        Assert.True( duplicates.Length == 0, $"{jobName}: duplicate shard names: {string.Join( ", ", duplicates )}" );
    }

    private static void AssertLegPartitionAndBuildCoverage( string jobName, CrossOsLeg leg, HashSet<string> allAssemblies )
    {
        var projectAssemblies = leg.Projects
            .Select( project => Path.GetFileName( project ) )
            .ToHashSet( StringComparer.Ordinal );

        var expectedSet = leg.Expected.ToHashSet( StringComparer.Ordinal );
        var excludedSet = leg.Excluded.ToHashSet( StringComparer.Ordinal );

        Assert.Equal( expectedSet.Count, leg.Expected.Length );
        Assert.Equal( excludedSet.Count, leg.Excluded.Length );
        Assert.True( projectAssemblies.SetEquals( expectedSet ),
            $"{jobName}/{leg.Shard}: projects and expected assembly lists do not match." );

        var overlap = expectedSet
            .Intersect( excludedSet, StringComparer.Ordinal )
            .ToArray( );

        Assert.True( overlap.Length == 0,
            $"{jobName}/{leg.Shard}: assemblies listed in both expected and excluded: {string.Join( ", ", overlap )}" );

        var combined = expectedSet
            .Union( excludedSet, StringComparer.Ordinal )
            .ToHashSet( StringComparer.Ordinal );

        var missing = allAssemblies
            .Except( combined, StringComparer.Ordinal )
            .ToArray( );

        var extra = combined
            .Except( allAssemblies, StringComparer.Ordinal )
            .ToArray( );

        Assert.True( missing.Length == 0,
            $"{jobName}/{leg.Shard}: test assemblies omitted from expected/excluded: {string.Join( ", ", missing )}" );
        Assert.True( extra.Length == 0,
            $"{jobName}/{leg.Shard}: unknown assemblies in expected/excluded: {string.Join( ", ", extra )}" );

        var buildsSolution = leg.BuildTargets.Contains( ProjectModel.SolutionFile, StringComparer.Ordinal );
        if ( !buildsSolution )
        {
            var unbuilt = leg.Projects
                .Where( project => !leg.BuildTargets.Contains( project, StringComparer.Ordinal ) )
                .ToArray( );

            Assert.True( unbuilt.Length == 0,
                $"{jobName}/{leg.Shard}: test projects missing from build_targets: {string.Join( ", ", unbuilt )}" );
        }
    }

    private static void AssertCrossOsUnionAndUniqueness( string jobName, CrossOsLeg[] legs, HashSet<string> expectedCrossOs )
    {
        var counts = new Dictionary<string, int>( StringComparer.Ordinal );
        foreach ( var leg in legs )
        {
            foreach ( var assembly in leg.Expected )
            {
                counts[assembly] = counts.GetValueOrDefault( assembly ) + 1;
            }
        }

        var forbidden = counts.Keys
            .Where( assembly => CrossOsExcludedAssemblies.Contains( assembly ) )
            .ToArray( );

        var uncovered = expectedCrossOs
            .Where( assembly => !counts.ContainsKey( assembly ) )
            .ToArray( );

        var duplicates = counts
            .Where( entry => entry.Key != LocalNames.ConfiguratorAssembly && entry.Key != LocalNames.LayoutAssembly && entry.Value > 1 )
            .Select( entry => $"{entry.Key} ({entry.Value} legs)" )
            .ToArray( );

        Assert.True( forbidden.Length == 0, $"{jobName}: excluded assemblies scheduled: {string.Join( ", ", forbidden )}" );
        Assert.True( uncovered.Length == 0, $"{jobName}: cross-OS assemblies uncovered: {string.Join( ", ", uncovered )}" );
        Assert.True( duplicates.Length == 0, $"{jobName}: unsharded assemblies run on multiple legs: {string.Join( ", ", duplicates )}" );
    }

    private static void AssertConfiguratorClassCoverage( string root, string jobName, CrossOsLeg[] legs )
    {
        AssertShardedAssemblyClassCoverage( root, jobName, legs, LocalNames.ConfiguratorProject, LocalNames.ConfiguratorFilterKey,
            leg => leg.ConfiguratorFilter, requireMultipleLegs: true );
    }

    private static void AssertLayoutClassCoverage( string root, string jobName, CrossOsLeg[] legs )
    {
        AssertShardedAssemblyClassCoverage( root, jobName, legs, LocalNames.LayoutProject, LocalNames.LayoutFilterKey,
            leg => leg.LayoutFilter, requireMultipleLegs: false );
    }

    private static void AssertShardedAssemblyClassCoverage( string root, string jobName, CrossOsLeg[] legs, string projectPath, string filterKey,
        Func<CrossOsLeg, string> getFilter, bool requireMultipleLegs )
    {
        var assemblyLegs = legs
            .Where( leg => leg.Projects.Contains( projectPath, StringComparer.Ordinal ) )
            .ToArray( );

        var assemblyName = Path.GetFileName( projectPath );
        var filterLabel = filterKey.TrimEnd( ':' );

        if ( requireMultipleLegs )
        {
            Assert.True( assemblyLegs.Length >= 2, $"{jobName}: expected {assemblyName} to be sharded across at least 2 legs." );
        }
        else
        {
            Assert.NotEmpty( assemblyLegs );

            if ( assemblyLegs.Length == 1 )
            {
                Assert.True( string.IsNullOrWhiteSpace( getFilter( assemblyLegs[0] ) ),
                    $"{jobName}/{assemblyLegs[0].Shard}: single-leg {assemblyName} must leave {filterLabel} empty so the whole assembly runs." );

                return;
            }
        }

        foreach ( var leg in assemblyLegs )
        {
            Assert.False( string.IsNullOrWhiteSpace( getFilter( leg ) ),
                $"{jobName}/{leg.Shard}: missing {filterLabel} for sharded {assemblyName}." );
        }

        var classes = ValidateWorkflowCoverageTests.DiscoverTestClasses( Path.Combine( root, projectPath ) );
        Assert.NotEmpty( classes );

        var hits = assemblyLegs.ToDictionary( leg => leg.Shard, _ => 0, StringComparer.Ordinal );
        var problems = new List<string>( );
        foreach ( var testClass in classes )
        {
            var matching = assemblyLegs
                .Where( leg => ValidateWorkflowFilter.Matches( getFilter( leg ), testClass + "." ) )
                .Select( leg => leg.Shard )
                .ToArray( );

            if ( matching.Length == 0 )
            {
                problems.Add( $"{jobName}: {testClass} matches no {assemblyName} leg" );
            }
            else if ( matching.Length > 1 )
            {
                problems.Add( $"{jobName}: {testClass} matches multiple {assemblyName} legs ({string.Join( ", ", matching )})" );
            }
            else
            {
                hits[matching[0]]++;
            }
        }

        foreach ( var (shard, count) in hits )
        {
            if ( count == 0 )
            {
                problems.Add( $"{jobName}/{shard}: {filterLabel} matched no test classes" );
            }
        }

        Assert.True( problems.Count == 0, string.Join( Environment.NewLine, problems ) );
    }

    private static void AssertKnownFailureRunsOnceOnFullSolutionLeg( string jobName, CrossOsLeg[] legs )
    {
        var knownLeg = Assert.Single( legs, leg => leg.RunKnown );

        Assert.True( knownLeg.BuildTargets.Contains( ProjectModel.SolutionFile, StringComparer.Ordinal ),
            $"{jobName}/{knownLeg.Shard}: the run_known leg must build {ProjectModel.SolutionFile}." );
    }

    private static void AssertArtifactNamesIncludeShard( string jobName, string[] jobLines )
    {
        var expectedPrefix = $"{jobName}-test-results-{LocalNames.ShardExpression}";
        var text = string.Join( '\n', jobLines );

        Assert.Contains( expectedPrefix, text, StringComparison.Ordinal );
    }

    private static CrossOsLeg[] ParseCrossOsLegs( string[] jobLines )
    {
        var legs = new List<CrossOsLeg>( );
        CrossOsLegBuilder? current = null;

        foreach ( var raw in jobLines )
        {
            if ( raw.StartsWith( LocalNames.StepsPrefix, StringComparison.Ordinal ) )
            {
                break;
            }

            var trimmed = raw.Trim( );
            if ( trimmed.StartsWith( LocalNames.ShardKey, StringComparison.Ordinal ) )
            {
                FlushLeg( legs, current );
                current = new CrossOsLegBuilder( ValidateWorkflowCoverageTests.Unquote( trimmed[LocalNames.ShardKey.Length..] ) );
            }
            else if ( current is not null )
            {
                ApplyMatrixField( current, trimmed );
            }
        }

        FlushLeg( legs, current );

        return legs.ToArray( );
    }

    private static void ApplyMatrixField( CrossOsLegBuilder leg, string trimmed )
    {
        if ( TryReadField( trimmed, LocalNames.BuildTargetsKey, out var buildTargets ) )
        {
            leg.BuildTargets = SplitSpaces( buildTargets );
        }
        else if ( TryReadField( trimmed, LocalNames.ProjectsKey, out var projects ) )
        {
            leg.Projects = SplitSpaces( projects );
        }
        else if ( TryReadField( trimmed, LocalNames.ConfiguratorFilterKey, out var filter ) )
        {
            leg.ConfiguratorFilter = filter;
        }
        else if ( TryReadField( trimmed, LocalNames.LayoutFilterKey, out var layoutFilter ) )
        {
            leg.LayoutFilter = layoutFilter;
        }
        else if ( TryReadField( trimmed, LocalNames.ExpectedKey, out var expected ) )
        {
            leg.Expected = SplitCommas( expected );
        }
        else if ( TryReadField( trimmed, LocalNames.ExcludedKey, out var excluded ) )
        {
            leg.Excluded = SplitCommas( excluded );
        }
        else if ( TryReadField( trimmed, LocalNames.RunKnownKey, out var runKnown ) )
        {
            leg.RunKnown = string.Equals( runKnown, LocalNames.TrueLiteral, StringComparison.Ordinal );
        }
        else if ( TryReadField( trimmed, LocalNames.RunBundleKey, out var runBundle ) )
        {
            leg.RunBundle = string.Equals( runBundle, LocalNames.TrueLiteral, StringComparison.Ordinal );
        }
    }

    private static bool TryReadField( string trimmed, string key, out string value )
    {
        if ( trimmed.StartsWith( key, StringComparison.Ordinal ) )
        {
            value = ValidateWorkflowCoverageTests.Unquote( trimmed[key.Length..] );

            return true;
        }

        value = string.Empty;

        return false;
    }

    private static void FlushLeg( List<CrossOsLeg> legs, CrossOsLegBuilder? builder )
    {
        if ( builder is null )
        {
            return;
        }

        Assert.NotEmpty( builder.BuildTargets );
        Assert.NotEmpty( builder.Projects );
        Assert.NotEmpty( builder.Expected );
        Assert.NotEmpty( builder.Excluded );
        legs.Add( builder.Build( ) );
    }

    private static string[] SplitSpaces( string text ) =>
        text.Split( ' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );

    private static string[] SplitCommas( string text ) =>
        text.Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries );

    private sealed record CrossOsLeg(
        string Shard,
        string[] BuildTargets,
        string[] Projects,
        string ConfiguratorFilter,
        string LayoutFilter,
        string[] Expected,
        string[] Excluded,
        bool RunKnown,
        bool RunBundle );

    private sealed class CrossOsLegBuilder( string shard )
    {
        public string[] BuildTargets { get; set; } = [];

        public string[] Projects { get; set; } = [];

        public string ConfiguratorFilter { get; set; } = string.Empty;

        public string LayoutFilter { get; set; } = string.Empty;

        public string[] Expected { get; set; } = [];

        public string[] Excluded { get; set; } = [];

        public bool RunKnown { get; set; }

        public bool RunBundle { get; set; }

        public CrossOsLeg Build( ) => new( shard, BuildTargets, Projects, ConfiguratorFilter, LayoutFilter, Expected, Excluded, RunKnown, RunBundle );
    }

    private static class LocalNames
    {
        public const string BuildTargetsKey = "build_targets:";

        public const string ConfiguratorAssembly = "SharpMarker.Configurator.Tests";

        public const string ConfiguratorFilterKey = "configurator_filter:";

        public const string ConfiguratorProject = "tests/SharpMarker.Configurator.Tests";

        public const string ExcludedKey = "excluded:";

        public const string ExpectedKey = "expected:";

        public const string LayoutAssembly = "SharpMarker.Configurator.Layout.Tests";

        public const string LayoutFilterKey = "layout_filter:";

        public const string LayoutProject = "tests/SharpMarker.Configurator.Layout.Tests";

        public const string MacJob = "macos";

        public const int MaxMacOsLegs = 5;

        public const string ProjectsKey = "projects:";

        public const string RunBundleKey = "run_bundle:";

        public const string RunKnownKey = "run_known:";

        public const string ShardExpression = "${{ matrix.shard }}";

        public const string ShardKey = "- shard:";

        public const string SingleNodeFlag = "'-m:1'";

        public const string StepsPrefix = "    steps:";

        public const string ToolProject = "tools/SharpMarker.Tool";

        public const string TrueLiteral = "true";

        public const string WindowsLaneJob = "windows-lane";
    }
}
