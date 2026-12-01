namespace SharpMarker.App.Tests;

public sealed class ConditionRefreshTests
{
    [Fact]
    public async Task ACompletionIsAcceptedOnlyOnceForItsActiveJob( )
    {
        var refresh = new ConditionRefresh( Task.CompletedTask );
        long revision = 0;
        refresh.Request( issued =>
        {
            revision = issued;

            return Task.CompletedTask;
        } );
        await refresh.Work;

        Assert.True( refresh.Complete( revision ) );
        Assert.False( refresh.Complete( revision ) );
    }

    /// <summary>A startup scan that failed does not stop the refreshes after it; the work still ends with its failure.</summary>
    [Fact]
    public async Task AFailedStartupStillRunsTheNextJobAndPassesItsFailureOn( )
    {
        var refresh = new ConditionRefresh( Task.FromException( new IOException( "catalogue unreadable" ) ) );
        var ran = false;

        refresh.Request( _ =>
        {
            ran = true;

            return Task.CompletedTask;
        } );

        await Assert.ThrowsAsync<IOException>( ( ) => refresh.Work );
        Assert.True( ran );
    }

    /// <summary>When the job after a failed startup fails too, the work ends with both failures, not only the last.</summary>
    [Fact]
    public async Task AJobThatFailsAfterAFailedStartupPassesOnBothFailures( )
    {
        var startup = new IOException( "catalogue unreadable" );
        var job = new InvalidOperationException( "refresh failed" );
        var refresh = new ConditionRefresh( Task.FromException( startup ) );

        refresh.Request( _ => Task.FromException( job ) );

        var failure = await Assert.ThrowsAsync<AggregateException>( ( ) => refresh.Work );
        Assert.Equal( [startup, job], failure.InnerExceptions );
    }

    /// <summary>Joined work that failed twice passes both failures on after a job that succeeds.</summary>
    [Fact]
    public async Task EveryJoinedFailureIsPassedOnAfterAJobThatSucceeds( )
    {
        var startup = new IOException( "catalogue unreadable" );
        var joined = new UnauthorizedAccessException( "recovery folder closed" );
        var refresh = new ConditionRefresh( Task.FromException( startup ) );
        refresh.Join( Task.FromException( joined ) );

        refresh.Request( _ => Task.CompletedTask );

        var failure = await Assert.ThrowsAsync<AggregateException>( ( ) => refresh.Work );
        Assert.Equal( [startup, joined], failure.InnerExceptions );
    }

    [Fact]
    public async Task AnUnknownRevisionCannotCompleteOrReplaceTheActiveJob( )
    {
        var refresh = new ConditionRefresh( Task.CompletedTask );
        Assert.False( refresh.Complete( 0 ) );
        long revision = 0;
        refresh.Request( issued =>
        {
            revision = issued;

            return Task.CompletedTask;
        } );
        await refresh.Work;

        Assert.False( refresh.Complete( revision + 1 ) );
        Assert.True( refresh.Complete( revision ) );
    }
}
