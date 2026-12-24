using Microsoft.Extensions.Logging;
using SharpMarker.Foundation;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Hosting;

/// <summary>
/// Owner-thread worker registry. Workers receive immutable requests and only publish owned completions. A worker returns the
/// payload type its request declares, so a worker that returns another payload does not compile.
/// </summary>
public sealed class OperationWorkers( Action<OwnerResult> post, ILogger logger ) : IDisposable
{
    private sealed record Flight( CancellationTokenSource Stop, Task Work );

    private readonly Dictionary<OperationId, Flight> _flights = [];

    private readonly List<Task> _joined = [];

    private bool _closed;

    public void CancelAll( OperationId? preserve = null, OperationPolicy? active = null )
    {
        foreach ( var pair in _flights )
        {
            if ( pair.Key != preserve && active?.TrySlot( pair.Key, out _ ) != true )
            {
                pair.Value.Stop.Cancel( );
            }
        }
    }

    public void Start<T>( OperationRequest<T> request, Func<CancellationToken, Task<OperationCompletion<T>>> work, IDisposable? owned = null )
        where T : notnull => Start( request.Operation, work, owned );

    /// <summary>Starts work that does not wait, such as a decode; it still runs on a worker thread.</summary>
    public void Start<T>( OperationRequest<T> request, Func<CancellationToken, OperationCompletion<T>> work, IDisposable? owned = null ) where T : notnull =>
        Start( request.Operation, stop => Task.FromResult( work( stop ) ), owned );

    /// <summary>Starts work whose result the owner retypes before delivery, as a session file's delivery becomes its resolved session.</summary>
    public void Start<T>( OperationId id, Func<CancellationToken, Task<OperationCompletion<T>>> work, IDisposable? owned = null ) where T : notnull
    {
        if ( _closed || _flights.Count >= 16 || _flights.ContainsKey( id ) )
        {
            owned?.Dispose( );
            post( new ServiceCompleted( id, OperationCompletion<T>.Failed( WorkerNoticeId.TooManyOperations ) ) );

            return;
        }

        var stop = new CancellationTokenSource( );
        var token = stop.Token;
        var task = Task.Run( async ( ) =>
        {
            OperationCompletion<T> result;
            try
            {
                result = await work( token )
                    .ConfigureAwait( false );
            }
            catch ( OperationCanceledException )
            {
                result = OperationCompletion<T>.Failed( token.IsCancellationRequested ? WorkerNoticeId.OperationCanceled : WorkerNoticeId.OperationTimeout );
            }
            catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
            {
                logger.LogWarning( error, "Service operation failed." );
                result = OperationCompletion<T>.Failed( WorkerNoticeId.OperationFailed );
            }

            finally
            {
                owned?.Dispose( );
            }

            post( new ServiceCompleted( id, result ) );
        } );

        _flights.Add( id, new( stop, task ) );
    }

    public void Cancel( OperationId id ) => _flights
        .GetValueOrDefault( id )
        ?.Stop.Cancel( );

    public void Complete( OperationId id )
    {
        if ( _flights.Remove( id, out var flight ) )
        {
            flight.Stop.Dispose( );
        }
    }

    /// <summary>Tracks work with its own cancellation and reply, so shutdown still waits for it.</summary>
    public void JoinAtShutdown( Task work )
    {
        _joined.RemoveAll( static task => task.IsCompleted );
        _joined.Add( work );
    }

    public void Finish( TimeSpan timeout )
    {
        foreach ( var flight in _flights.Values )
        {
            flight.Stop.Cancel( );
        }

        var work = _flights.Values
            .Select( flight => flight.Work )
            .Concat( _joined );

        ShutdownWait.For( Task.WhenAll( work ), timeout );
    }

    public void Dispose( )
    {
        _closed = true;
        foreach ( var flight in _flights.Values )
        {
            flight.Stop.Cancel( );
            _ = flight.Work.ContinueWith( _ => flight.Stop.Dispose( ), CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default );
        }

        _flights.Clear( );
        _joined.Clear( );
    }
}
