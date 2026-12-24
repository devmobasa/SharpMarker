using System.Collections.Concurrent;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Hosting.Tests;

public sealed class OperationWorkersTests
{
    [Fact]
    public async Task CancellationReturnsThroughTheOwnerQueueAndKeepsItsOperationIdentity( )
    {
        using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
        var posted = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var entered = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        using var workers = new OperationWorkers( result =>
        {
            queue.Post( result );
            posted.SetResult( );
        }, NullLogger.Instance );

        var operation = new OperationId( 42 );
        workers.Start<OperationMessage>( operation, async stop =>
        {
            entered.SetResult( );
            await Task.Delay( Timeout.InfiniteTimeSpan, stop );

            return new OperationMessage( "Unexpected success" );
        } );

        await entered.Task.WaitAsync( TestContext.Current.CancellationToken );
        workers.Cancel( operation );
        await posted.Task.WaitAsync( TestContext.Current.CancellationToken );
        queue.Drain( result =>
        {
            using ( result )
            {
                var completion = Assert.IsType<ServiceCompleted>( result );
                Assert.Equal( operation, completion.Operation );
                var typed = Assert.IsType<OperationCompletion<OperationMessage>>( completion.Take( ) );
                Assert.Equal( "Operation canceled", typed.Describe( UiText.English ) );
                workers.Complete( operation );
            }
        } );
    }

    [Fact]
    public async Task AQueueClosedDuringWorkDisposesTheLatePayloadOnce( )
    {
        using var queue = new CompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var workers = new OperationWorkers( result => queue.Post( result ), NullLogger.Instance );
        var payload = new OwnedPayload( );
        var release = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        workers.Start<OwnedPayload>( new OperationId( 1 ), async _ =>
        {
            await release.Task;

            return payload;
        } );

        queue.Dispose( );
        release.SetResult( );
        workers.Finish( TimeSpan.FromSeconds( 3 ) );

        Assert.Equal( 1, payload.Releases );
    }

    [Fact]
    public async Task WorkerReleasesItsSnapshotLeaseBeforePostingAndOnRejectedAdmission( )
    {
        var lease = new OwnedPayload( );
        var posted = new TaskCompletionSource<int>( TaskCreationOptions.RunContinuationsAsynchronously );
        using var workers = new OperationWorkers( result =>
        {
            result.Dispose( );
            posted.TrySetResult( lease.Releases );
        }, NullLogger.Instance );

        workers.Start( new OperationId( 1 ), _ => Task.FromResult<OperationCompletion<OperationMessage>>( new OperationMessage( "Done" ) ), lease );
        Assert.Equal( 1, await posted.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken ) );
        workers.Complete( new( 1 ) );
        workers.Dispose( );
        var rejected = new OwnedPayload( );
        workers.Start<OperationMessage>( new OperationId( 2 ), _ => throw new InvalidOperationException( "Must not start" ), rejected );
        Assert.Equal( 1, rejected.Releases );
    }

    [Fact]
    public async Task AWorkerDeadlineIsReportedSeparatelyFromCancellationAndRetainsNoLease( )
    {
        var posted = new TaskCompletionSource<OperationCompletion>( TaskCreationOptions.RunContinuationsAsynchronously );
        var lease = new OwnedPayload( );
        using var workers = new OperationWorkers( result =>
        {
            using ( result )
            {
                posted.SetResult( (( ServiceCompleted ) result).Take( ) );
            }
        }, NullLogger.Instance );

        workers.Start<OperationMessage>( new OperationId( 1 ), _ => throw new OperationCanceledException( "A worker-local budget expired" ), lease );
        var completion = await posted.Task.WaitAsync( TimeSpan.FromSeconds( 5 ), TestContext.Current.CancellationToken );
        Assert.Equal( "Operation timed out", completion.Describe( UiText.English ) );
        Assert.Equal( 1, lease.Releases );
    }

    private sealed class OwnedPayload : IDisposable
    {
        internal int Releases { get; private set; }

        public void Dispose( ) => Releases++;
    }

    private sealed class CompletionQueue<T>( Action<T> dispose ) : IDisposable
    {
        private readonly ConcurrentQueue<T> _queue = new( );

        private readonly object _gate = new( );

        private bool _closed;

        internal bool Post( T result )
        {
            lock ( _gate )
            {
                if ( _closed )
                {
                    dispose( result );

                    return false;
                }

                _queue.Enqueue( result );

                return true;
            }
        }

        internal void Drain( Action<T> handle )
        {
            while ( _queue.TryDequeue( out var result ) )
            {
                handle( result );
            }
        }

        public void Dispose( )
        {
            lock ( _gate )
            {
                if ( _closed )
                {
                    return;
                }

                _closed = true;
                Drain( dispose );
            }
        }
    }
}
