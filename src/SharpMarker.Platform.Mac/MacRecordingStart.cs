using SharpMarker.Foundation;

namespace SharpMarker.Platform.Mac;

/// <summary>Transfers a newly created stream to its awaiting owner.</summary>
internal sealed class MacRecordingStart : IDisposable
{
    private readonly TaskCompletionSource<IMacRecordingStream> _completion = new( TaskCreationOptions.RunContinuationsAsynchronously );

    private readonly CancellationTokenRegistration _cancelled;

    private int _claimed;

    internal MacRecordingStart( CancellationToken stop )
    {
        _cancelled = stop.Register( ( ) =>
        {
            if ( Interlocked.CompareExchange( ref _claimed, 1, 0 ) == 0 )
            {
                _completion.TrySetCanceled( stop );
            }
        } );
    }

    internal Task<IMacRecordingStream> Task => _completion.Task;

    internal void Create( Func<IMacRecordingStream> create )
    {
        // Cancellation may win before creation. Once creation starts, the awaiting owner must receive its handle or failure.
        if ( Interlocked.CompareExchange( ref _claimed, 1, 0 ) != 0 )
        {
            return;
        }

        try
        {
            var stream = create( );
            _completion.TrySetResult( stream );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            _completion.TrySetException( error );
        }
    }

    internal void Fail( Exception error )
    {
        if ( Interlocked.CompareExchange( ref _claimed, 1, 0 ) == 0 )
        {
            _completion.TrySetException( error );
        }
    }

    public void Dispose( ) => _cancelled.Dispose( );
}
