using System.Globalization;

namespace Wayscriber.Architecture.Tests;

/// <summary>
/// Guards cache-write isolation and readability shard wiring in <c>.github/workflows/validate.yml</c> so partial-restore jobs cannot
/// poison the shared NuGet cache and <c>gates-readability</c> always covers every shard and runs its single-run checks once. Also guards
/// that <c>main.yml</c> leaves out those checks only for files that a pull request has validated.
/// </summary>
public sealed class ValidateWorkflowGuardsTests
{
    private static readonly HashSet<string> FullSolutionNuGetSavers = new( StringComparer.Ordinal )
    {
        "release-build",
        "windows-lane"
    };

    [Fact]
    public void OnlyFullSolutionRestoreJobsSaveTheSharedNuGetCache( )
    {
        var workflowLines = ValidateWorkflowCoverageTests.WorkflowLines( ProjectModel.RepositoryRoot( ) );
        var jobs = ValidateWorkflowParser.ParseJobs( workflowLines );

        Assert.NotEmpty( jobs );

        var missingSavers = FullSolutionNuGetSavers
            .Where( saver => !jobs.ContainsKey( saver ) )
            .ToArray( );

        Assert.True( missingSavers.Length == 0, $"Allowed NuGet cache savers missing from validate.yml: {string.Join( ", ", missingSavers )}" );

        var problems = new List<string>( );
        foreach ( var (jobName, jobLines) in jobs )
        {
            CheckJobNuGetCaches( jobName, jobLines, problems );
        }

        Assert.True( problems.Count == 0, string.Join( Environment.NewLine, problems ) );
    }

    [Fact]
    public void WindowsLaneGatesNuGetCacheWritesToFullSolutionLeg( )
    {
        var workflowLines = ValidateWorkflowCoverageTests.WorkflowLines( ProjectModel.RepositoryRoot( ) );
        var jobLines = ValidateWorkflowCoverageTests.JobLines( workflowLines, LocalNames.WindowsLaneJob );
        var steps = ValidateWorkflowParser.ParseSteps( jobLines );
        var nuGetSteps = steps
            .Where( IsNuGetCacheStep )
            .ToArray( );

        Assert.NotEmpty( nuGetSteps );

        var writableSteps = nuGetSteps
            .Where( step => IsWritableCacheAction( step.Uses ) )
            .ToArray( );

        var restoreSteps = nuGetSteps
            .Where( step => step.Uses.StartsWith( LocalNames.CacheRestorePrefix, StringComparison.Ordinal ) )
            .ToArray( );

        var writableStep = Assert.Single( writableSteps );

        Assert.Equal( LocalNames.RunKnownTrueCondition, NormalizeExpression( writableStep.If ) );
        Assert.NotEmpty( restoreSteps );
        Assert.Equal( nuGetSteps.Length, writableSteps.Length + restoreSteps.Length );

        foreach ( var restoreStep in restoreSteps )
        {
            Assert.Equal( LocalNames.RunKnownNotTrueCondition, NormalizeExpression( restoreStep.If ) );
        }
    }

    [Fact]
    public void ReadabilityGateShardsCoverEverySliceAndGateExtrasOnFirstJobIndex( )
    {
        var workflowLines = ValidateWorkflowCoverageTests.WorkflowLines( ProjectModel.RepositoryRoot( ) );
        var jobLines = ValidateWorkflowCoverageTests.JobLines( workflowLines, LocalNames.GatesReadabilityJob );
        var shards = ValidateWorkflowParser.ParseMatrixShards( jobLines );

        AssertShardCoverage( shards );

        var steps = ValidateWorkflowParser.ParseSteps( jobLines );
        AssertReadabilityStepWiredToMatrixShard( steps );
        AssertSingleRunStep( steps, LocalNames.InterfaceTextInventoryStep, LocalNames.I18nInventoryCommand, LocalNames.CheckFlag );
        AssertSingleRunStep( steps, LocalNames.WhitespaceStep, LocalNames.GitDiffCheckCommand );
    }

    [Fact]
    public void APushToMainRunsValidateUnlessAPullRequestValidatedItsFiles( )
    {
        var root = ProjectModel.RepositoryRoot( );
        var main = File.ReadAllText( Path.Combine( root, ".github", "workflows", "main.yml" ) );

        Assert.Contains( LocalNames.PushToMain, main, StringComparison.Ordinal );
        Assert.Contains( LocalNames.ValidateUnlessReused, main, StringComparison.Ordinal );
    }

    private static void CheckJobNuGetCaches( string jobName, string[] jobLines, List<string> problems )
    {
        var steps = ValidateWorkflowParser.ParseSteps( jobLines );
        var isAllowedSaver = FullSolutionNuGetSavers.Contains( jobName );
        var hasWritableNuGetCache = false;
        var hasFullSolutionRestore = false;

        foreach ( var step in steps )
        {
            if ( StepRunsFullSolutionRestore( step ) )
            {
                hasFullSolutionRestore = true;
            }

            if ( !IsNuGetCacheStep( step ) )
            {
                continue;
            }

            if ( isAllowedSaver )
            {
                if ( IsWritableCacheAction( step.Uses ) )
                {
                    hasWritableNuGetCache = true;
                }
            }
            else if ( !step.Uses.StartsWith( LocalNames.CacheRestorePrefix, StringComparison.Ordinal ) )
            {
                problems.Add( $"{jobName}: NuGet cache step must use '{LocalNames.CacheRestorePrefix}*', found '{step.Uses}'." );
            }
        }

        if ( isAllowedSaver )
        {
            if ( !hasWritableNuGetCache )
            {
                problems.Add( $"{jobName}: allowed NuGet cache saver has no writable '{LocalNames.CacheWritePrefix}*' NuGet cache step." );
            }

            if ( !hasFullSolutionRestore )
            {
                problems.Add( $"{jobName}: allowed NuGet cache saver does not run '{LocalNames.FullSolutionRestore}'." );
            }
        }
    }

    private static bool StepRunsFullSolutionRestore( WorkflowStep step )
    {
        if ( ValidateWorkflowParser.IsDisabledCondition( step.If ) )
        {
            return false;
        }

        foreach ( var raw in step.Lines )
        {
            var trimmed = ValidateWorkflowParser.StripComment( raw ).Trim( );
            if ( trimmed.Length == 0 || trimmed.StartsWith( '#' ) )
            {
                continue;
            }

            if ( trimmed.Contains( LocalNames.FullSolutionRestore, StringComparison.Ordinal ) )
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsNuGetCacheStep( WorkflowStep step )
    {
        if ( !step.Uses.StartsWith( LocalNames.CacheActionPrefix, StringComparison.Ordinal ) )
        {
            return false;
        }

        var targetsNuGetPath = step.Path.Contains( LocalNames.NuGetPackagesSegment, StringComparison.OrdinalIgnoreCase );
        var targetsNuGetKey = step.Key.Contains( LocalNames.NuGetKeyToken, StringComparison.OrdinalIgnoreCase );

        return targetsNuGetPath || targetsNuGetKey;
    }

    private static bool IsWritableCacheAction( string uses ) => uses.StartsWith( LocalNames.CacheWritePrefix, StringComparison.Ordinal );

    private static string NormalizeExpression( string condition )
    {
        var normalized = condition.Trim( );
        if ( normalized.StartsWith( "${{", StringComparison.Ordinal ) && normalized.EndsWith( "}}", StringComparison.Ordinal ) )
        {
            return normalized[3..^2].Trim( );
        }

        return normalized;
    }

    private static void AssertShardCoverage( string[] shards )
    {
        Assert.NotEmpty( shards );

        int? expectedTotal = null;
        var seenIndices = new HashSet<int>( );
        foreach ( var entry in shards )
        {
            var (index, total) = ParseShardEntry( entry );
            if ( expectedTotal is null )
            {
                expectedTotal = total;
            }
            else
            {
                Assert.True( total == expectedTotal.Value,
                    $"gates-readability matrix.shard has mismatched totals: '{entry}' disagrees with total {expectedTotal.Value}." );
            }

            Assert.True( seenIndices.Add( index ), $"gates-readability matrix.shard contains duplicate slice '{entry}'." );
        }

        var missing = Enumerable
            .Range( 1, expectedTotal!.Value )
            .Where( index => !seenIndices.Contains( index ) )
            .Select( index => $"{index}/{expectedTotal.Value}" )
            .ToArray( );

        Assert.True( missing.Length == 0, $"gates-readability matrix.shard is missing slice(s): {string.Join( ", ", missing )}" );
    }

    private static (int Index, int Total) ParseShardEntry( string entry )
    {
        var parts = entry.Split( '/' );
        Assert.True( parts.Length == 2, $"gates-readability matrix.shard entry '{entry}' must be formatted as 'index/total'." );

        var parsedIndex = int.TryParse( parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var index );
        var parsedTotal = int.TryParse( parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var total );

        Assert.True( parsedIndex && parsedTotal && total >= 1 && index >= 1 && index <= total,
            $"gates-readability matrix.shard entry '{entry}' must be a valid 1-based slice." );

        return (index, total);
    }

    private static void AssertReadabilityStepWiredToMatrixShard( WorkflowStep[] steps )
    {
        var step = Assert.Single( steps, candidate => candidate.FullText.Contains( LocalNames.ReadabilityShardCommand, StringComparison.Ordinal ) );

        Assert.True( string.IsNullOrEmpty( step.If ), "Readability build negative controls step must not have an 'if:' condition." );
        Assert.Contains( LocalNames.ShardExpression, step.FullText, StringComparison.Ordinal );
    }

    private static void AssertSingleRunStep( WorkflowStep[] steps, string stepName, params string[] expectedTokens )
    {
        var step = Assert.Single( steps, candidate => string.Equals( candidate.Name, stepName, StringComparison.Ordinal ) );

        Assert.Equal( LocalNames.FirstJobIndexCondition, step.If );
        foreach ( var token in expectedTokens )
        {
            Assert.Contains( token, step.FullText, StringComparison.Ordinal );
        }
    }

    private static class LocalNames
    {
        public const string CacheActionPrefix = "actions/cache";

        public const string CacheRestorePrefix = "actions/cache/restore@";

        public const string CacheWritePrefix = "actions/cache@";

        public const string CheckFlag = "--check";

        public const string FirstJobIndexCondition = "strategy.job-index == 0";

        public const string FullSolutionRestore = "dotnet restore Wayscriber.slnx";

        public const string GatesReadabilityJob = "gates-readability";

        public const string GitDiffCheckCommand = "git diff --check";

        public const string I18nInventoryCommand = "i18n inventory";

        public const string InterfaceTextInventoryStep = "Interface text inventory";

        public const string NuGetKeyToken = "nuget";

        public const string NuGetPackagesSegment = ".nuget/packages";

        public const string PushToMain = "\non:\n  push:\n    branches: [main]\n";

        public const string ReadabilityShardCommand = "smtool.dll validate readability --shard";

        public const string RunKnownNotTrueCondition = "matrix.run_known != true";

        public const string RunKnownTrueCondition = "matrix.run_known == true";

        public const string ShardExpression = "${{ matrix.shard }}";

        /// <summary>The run is empty when none was found and when the lookup failed, and Validate runs in both cases.</summary>
        public const string ValidateUnlessReused =
            "    if: ${{ !cancelled() && needs.reuse.outputs.run == '' }}\n    uses: ./.github/workflows/validate.yml\n";

        public const string WhitespaceStep = "Whitespace";

        public const string WindowsLaneJob = "windows-lane";
    }
}
