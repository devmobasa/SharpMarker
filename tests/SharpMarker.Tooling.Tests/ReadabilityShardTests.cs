using System.Diagnostics;
using System.Globalization;
using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class ReadabilityShardTests
{
    private const int HeavyJobCount = 8;

    private const int MediumJobCount = 36;

    private const int LightJobCount = 12;

    [Theory]
    [InlineData( "1/1", 1, 1 )]
    [InlineData( "1/2", 1, 2 )]
    [InlineData( "2/2", 2, 2 )]
    [InlineData( "2/3", 2, 3 )]
    [InlineData( "3/3", 3, 3 )]
    public void ValidShardSpecsParseToOneBasedIndexAndTotal( string text, int expectedIndex, int expectedTotal )
    {
        var shard = ReadabilityShard.Parse( text );

        Assert.Equal( expectedIndex, shard.Index );
        Assert.Equal( expectedTotal, shard.Total );
        Assert.Equal( text, shard.ToString( ) );
    }

    [Theory]
    [InlineData( "" )]
    [InlineData( "   " )]
    [InlineData( "1" )]
    [InlineData( "1/2/3" )]
    [InlineData( "0/2" )]
    [InlineData( "3/2" )]
    [InlineData( "1/0" )]
    [InlineData( "-1/2" )]
    [InlineData( "1/-2" )]
    [InlineData( "a/2" )]
    [InlineData( "1/b" )]
    [InlineData( " 1/2" )]
    [InlineData( "1/2 " )]
    public void InvalidShardSpecsAreRejected( string text )
    {
        Assert.Throws<ArgumentException>( ( ) => ReadabilityShard.Parse( text ) );
    }

    [Theory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    [InlineData( 3 )]
    public void ShardPartitioningCoversEveryJobOnceWithoutGapsOrOverlap( int total )
    {
        var jobs = CreateSampleJobs( );

        var seen = new List<int>( );
        for ( var index = 1; index <= total; index++ )
        {
            var slice = ReadabilityProbeRunner.SelectShard( jobs, new ReadabilityShard( index, total ) );

            Assert.NotEmpty( slice );
            seen.AddRange( slice.Select( job => job.OutputIndex ) );
        }

        Assert.Equal( jobs.Length, seen.Count );
        Assert.Equal( jobs.Select( job => job.OutputIndex ).Order( ), seen.Order( ) );
    }

    [Fact]
    public void SelectShardRejectsAShardThatMatchesZeroJobs( )
    {
        var jobs = CreateSampleJobs( );

        var error = Assert.Throws<ArgumentException>( ( ) =>
            ReadabilityProbeRunner.SelectShard( jobs, new ReadabilityShard( jobs.Length + 1, jobs.Length + 1 ) ) );

        Assert.Contains( "selected 0 of 56", error.Message, StringComparison.Ordinal );
    }

    [Fact]
    public void NullShardReturnsAllJobsOrderedByPriorityThenOutputIndex( )
    {
        var jobs = CreateSampleJobs( );

        var selected = ReadabilityProbeRunner.SelectShard( jobs, shard: null );

        Assert.Equal( jobs.Length, selected.Count );
        Assert.Equal( OrderedOutputIndices( jobs ), selected.Select( job => job.OutputIndex ) );
    }

    [Fact]
    public void TwoShardsBalanceHeavyMediumAndLightJobsEvenly( )
    {
        var jobs = CreateSampleJobs( );

        var first = ReadabilityProbeRunner.SelectShard( jobs, new ReadabilityShard( 1, 2 ) );
        var second = ReadabilityProbeRunner.SelectShard( jobs, new ReadabilityShard( 2, 2 ) );

        for ( var priority = 0; priority <= 2; priority++ )
        {
            var firstCount = first.Count( job => job.Priority == priority );
            var secondCount = second.Count( job => job.Priority == priority );

            Assert.InRange( Math.Abs( firstCount - secondCount ), 0, 1 );
        }
    }

    [Theory]
    [InlineData( 1, 6, 1 )]
    [InlineData( 2, 6, 1 )]
    [InlineData( 4, 6, 3 )]
    [InlineData( 7, 6, 6 )]
    [InlineData( 16, 6, 6 )]
    public void DefaultWorkerCountLeavesHeadroomOnSmallRunnersAndRespectsCap( int processorCount, int maxConcurrency, int expected )
    {
        Assert.Equal( expected, ReadabilityProbeRunner.DefaultWorkerCount( processorCount, maxConcurrency ) );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task RunStreamsCompletedPassLinesAndAddsControlContextToFailures( )
    {
        using var output = new StringWriter( );
        ReadabilityProbeJob[] jobs =
        [
            new( 0, 0, "first-control", "dotnet build First.csproj", ( _, _ ) => Task.FromResult( "PASS First.csproj" ) ),
            new( 1, 1, "failing-control", "dotnet build Failing.csproj -p:RunAnalyzers=false",
                ( _, _ ) => Task.FromException<string>( new InvalidDataException( "missing diagnostic" ) ) )
        ];

        var error = await Assert.ThrowsAsync<InvalidDataException>( ( ) =>
            ReadabilityProbeRunner.Run( jobs, maxConcurrency: 1, output, TestContext.Current.CancellationToken ) );

        Assert.Contains( "PASS First.csproj", output.ToString( ), StringComparison.Ordinal );
        Assert.Contains( "failing-control", error.Message, StringComparison.Ordinal );
        Assert.Contains( "dotnet build Failing.csproj -p:RunAnalyzers=false", error.Message, StringComparison.Ordinal );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task RunDoesNotDoubleWrapPreformattedReadabilityFailure( )
    {
        using var output = new StringWriter( );
        var originalMessage = "Readability negative control 'NoWarn guard' failed (dotnet build Interaction -p:NoWarn=SMSTYLE001): missing SMSTYLE001";
        ReadabilityProbeJob[] jobs =
        [
            new( 0, 0, "generated status, severity, NoWarn and RunAnalyzers guards",
                "dotnet build Interaction -p:NoWarn=SMSTYLE001 -p:RunAnalyzers=false",
                ( _, _ ) => Task.FromException<string>( new InvalidDataException( originalMessage ) ) )
        ];

        var error = await Assert.ThrowsAsync<InvalidDataException>( ( ) =>
            ReadabilityProbeRunner.Run( jobs, maxConcurrency: 1, output, TestContext.Current.CancellationToken ) );

        Assert.Equal( originalMessage, error.Message );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task RunIncludesControlContextOnTimeoutAndPreservesCompletedPassLines( )
    {
        using var output = new StringWriter( );
        ReadabilityProbeJob[] jobs =
        [
            new( 0, 0, "completed-control", "dotnet build Done.csproj", ( _, _ ) => Task.FromResult( "PASS Done.csproj" ) ),
            new( 1, 1, "timed-out-control", "dotnet build Slow.csproj -p:NoWarn=SMSTYLE001",
                ( _, _ ) => Task.FromException<string>( new TimeoutException( "Command exceeded its deadline: dotnet" ) ) )
        ];

        var error = await Assert.ThrowsAsync<TimeoutException>( ( ) =>
            ReadabilityProbeRunner.Run( jobs, maxConcurrency: 1, output, TestContext.Current.CancellationToken ) );

        Assert.Contains( "PASS Done.csproj", output.ToString( ), StringComparison.Ordinal );
        Assert.Contains( "timed-out-control", error.Message, StringComparison.Ordinal );
        Assert.Contains( "dotnet build Slow.csproj -p:NoWarn=SMSTYLE001", error.Message, StringComparison.Ordinal );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public async Task ConcurrentTimeoutDoesNotKillSiblingWorkerBeforeCancellationAndCleansUpAfterwards( )
    {
        using var work = new Workspace( );
        using var output = new StringWriter( );
        var siblingPidFile = Path.Combine( work.Root, "sibling.pid" );

        ReadabilityProbeJob[] jobs =
        [
            new( 0, 0, "healthy-sibling", "sleep 5", async ( session, token ) =>
            {
                var result = await ToolProcess.Run(
                    "/bin/sh",
                    ["-c", "printf '%s\n' \"$$\" > \"$1\"; exec sleep 5", "sibling", siblingPidFile],
                    work.Root,
                    timeout: TimeSpan.FromSeconds( 10 ),
                    cancellation: token,
                    shared: session,
                    killSharedOnFailure: false )
                    .ConfigureAwait( false );

                if ( result.ExitCode != 0 )
                {
                    throw new InvalidDataException( $"Sibling exited unexpectedly with code {result.ExitCode}." );
                }

                return "PASS healthy-sibling";
            } ),
            new( 0, 1, "timed-out-worker", "dotnet build TimedOut.csproj", async ( session, token ) =>
            {
                await WaitForPidFileAsync( siblingPidFile, token )
                    .ConfigureAwait( false );

                await ToolProcess.Run(
                    "/bin/sh",
                    ["-c", "exec sleep 5"],
                    work.Root,
                    timeout: TimeSpan.FromMilliseconds( 150 ),
                    cancellation: token,
                    shared: session,
                    killSharedOnFailure: false )
                    .ConfigureAwait( false );

                return "PASS timed-out-worker";
            } )
        ];

        var error = await Assert.ThrowsAsync<TimeoutException>( ( ) =>
            ReadabilityProbeRunner.RunWithWorkerCount( jobs, workerCount: 2, output, TestContext.Current.CancellationToken ) );

        Assert.Contains( "timed-out-worker", error.Message, StringComparison.Ordinal );
        Assert.Contains( "dotnet build TimedOut.csproj", error.Message, StringComparison.Ordinal );

        var siblingPid = int.Parse( File.ReadAllText( siblingPidFile ).Trim( ), CultureInfo.InvariantCulture );
        Assert.True( await WaitForProcessExitAsync( siblingPid ), $"Sibling process {siblingPid} survived runner cleanup." );
    }

    [Fact]
    [Trait( "Category", "Linux" )]
    public void CreateSessionsSharesOneOwnershipTokenWithPerWorkerRegistries( )
    {
        using var work = new Workspace( );

        var sessions = ReadabilityProbeRunner.CreateSessions( work.Root, count: 3 );

        Assert.Equal( 3, sessions.Length );
        Assert.Single( sessions.Select( session => session.Token ).Distinct( StringComparer.Ordinal ) );
        Assert.Equal( 3, sessions.Select( session => session.Registry ).Distinct( StringComparer.Ordinal ).Count( ) );
    }

    private static async Task WaitForPidFileAsync( string pidFile, CancellationToken cancellation )
    {
        var deadline = Stopwatch.StartNew( );
        while ( deadline.Elapsed < TimeSpan.FromSeconds( 3 ) )
        {
            if ( File.Exists( pidFile ) && File.ReadAllText( pidFile ).Trim( ).Length > 0 )
            {
                return;
            }

            await Task
                .Delay( 10, cancellation )
                .ConfigureAwait( false );
        }

        throw new TimeoutException( "Sibling worker did not record its PID in time." );
    }

    private static async Task<bool> WaitForProcessExitAsync( int pid )
    {
        var proc = new ProcReader( );
        var deadline = Stopwatch.StartNew( );
        while ( deadline.Elapsed < TimeSpan.FromSeconds( 2 ) )
        {
            var identity = proc.Identity( pid );
            if ( identity is null or { State: 'Z' or 'X' } )
            {
                return true;
            }

            await Task
                .Delay( 20 )
                .ConfigureAwait( false );
        }

        return false;
    }

    private static int[] OrderedOutputIndices( IEnumerable<ReadabilityProbeJob> jobs )
    {
        return jobs
            .OrderBy( job => job.Priority )
            .ThenBy( job => job.OutputIndex )
            .Select( job => job.OutputIndex )
            .ToArray( );
    }

    private static ReadabilityProbeJob[] CreateSampleJobs( )
    {
        var jobs = new List<ReadabilityProbeJob>( );
        var outputIndex = 0;
        for ( var i = 0; i < HeavyJobCount; i++ )
        {
            jobs.Add( CreateJob( priority: 0, outputIndex++ ) );
        }

        for ( var i = 0; i < MediumJobCount; i++ )
        {
            jobs.Add( CreateJob( priority: 1, outputIndex++ ) );
        }

        for ( var i = 0; i < LightJobCount; i++ )
        {
            jobs.Add( CreateJob( priority: 2, outputIndex++ ) );
        }

        return jobs.ToArray( );
    }

    private static ReadabilityProbeJob CreateJob( int priority, int outputIndex )
    {
        return new ReadabilityProbeJob( priority, outputIndex, $"job-{outputIndex}", $"dotnet build Job{outputIndex}.csproj",
            ( _, _ ) => Task.FromResult( $"job-{outputIndex}" ) );
    }
}
