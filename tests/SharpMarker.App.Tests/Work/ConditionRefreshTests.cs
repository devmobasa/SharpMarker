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
