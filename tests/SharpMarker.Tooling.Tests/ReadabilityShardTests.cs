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
        return new ReadabilityProbeJob( priority, outputIndex, ( _, _ ) => Task.FromResult<string?>( $"job-{outputIndex}" ) );
    }
}
