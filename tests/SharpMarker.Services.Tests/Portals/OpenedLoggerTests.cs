using Microsoft.Extensions.Logging;
using SharpMarker.Interaction.Operations;
using SharpMarker.Services.Portals;
using Xunit.Sdk;

namespace SharpMarker.Services.Tests;

public sealed class OpenedLoggerTests
{
    private const int BeyondPreviousWaitMilliseconds = 3250;

    [Fact( Timeout = 10_000 )]
    public async Task AnOperationFailureIsReportedWithoutWaitingForReadiness( )
    {
        var logger = new OpenedLogger( );
        var operation = Task.FromResult( new PortalFolderResult( new DiagnosticWorkerNotice( "startup connection failed" ), true ) );

        var error = await Assert.ThrowsAnyAsync<XunitException>( ( ) => logger.WaitForOpenAsync( operation, TestContext.Current.CancellationToken ) );

        Assert.Contains( "startup connection failed", error.Message, StringComparison.Ordinal );
        Assert.False( logger.Opened.Task.IsCompleted );
    }

    [Fact( Timeout = 10_000 )]
    public async Task ClientReadinessUsesTheOverallTestDeadline( )
    {
        var logger = new OpenedLogger( );
        var operation = new TaskCompletionSource<PortalFolderResult>( TaskCreationOptions.RunContinuationsAsynchronously );
        var waiting = logger.WaitForOpenAsync( operation.Task, TestContext.Current.CancellationToken );
        await Task.Delay( BeyondPreviousWaitMilliseconds, TestContext.Current.CancellationToken );
        logger.LogDebug( "The client request is open." );
        await waiting;

        Assert.False( operation.Task.IsCompleted );
    }
}
