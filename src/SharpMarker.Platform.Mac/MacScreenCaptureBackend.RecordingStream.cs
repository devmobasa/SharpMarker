using SharpMarker.Foundation;

namespace SharpMarker.Platform.Mac;

public sealed partial class MacScreenCaptureBackend
{
    private sealed class RecordingStream : IMacRecordingStream
    {
        private readonly MacCaptureTarget _target;

        private readonly DisplayGeometry _geometry;

        private readonly Action _ended;

        private readonly nint _queue;

        private readonly nint _observer;

        private readonly nint _stream;

        private readonly TaskCompletionSource _ready = new( TaskCreationOptions.RunContinuationsAsynchronously );

        private readonly CancellationTokenSource _pulseStop = new( );

        private readonly Task _start;

        private readonly Task _pulse;

        private readonly object _stopGate = new( );

        private RecordingWriter? _writer;

        private Task? _stop;

        private int _stopping;

        private int _failed;

        private bool _attached;

        internal RecordingStream( nint filter, nint configuration, MacCaptureTarget target, DisplayGeometry geometry, string path, Action ended )
        {
            _target = target;
            _geometry = geometry;
            _ended = ended;

            // native callback queue and observer
            _queue = CreateQueue( NativeNames.RecordingQueue, 0 );

            _observer = Get( ObserverClass.Value, Sel( "new" ) );

            // capture stream
            _stream = InitFilter( Get( Class( "SCStream" ), Sel( "alloc" ) ),
                Sel( "initWithFilter:configuration:delegate:" ), filter, configuration, _observer );
            if ( _queue == 0 || _observer == 0 || _stream == 0 )
            {
                Release( _stream );
                Release( _observer );
                if ( _queue != 0 )
                {
                    ReleaseQueue( _queue );
                }

                throw new IOException( "The native recording stream could not be created." );
            }

            RecordingObservers.TryAdd( _observer, this );

            _start = StartAsync( path );
            _pulse = PulseAsync( );
        }

        public Task Ready => _ready.Task;

        private async Task StartAsync( string path )
        {
            try
            {
                await OnMediaQueue( _queue, ( ) =>
                {
                    _writer = new( path, _target.PixelWidth, _target.PixelHeight );
                    _attached = AddStreamOutput( _stream, Sel( "addStreamOutput:type:sampleHandlerQueue:error:" ), _observer, NativeNames.ScreenOutput,
                        _queue, out var error );
                    if ( !_attached || error != 0 )
                    {
                        throw new IOException( "ScreenCaptureKit refused the video output." );
                    }
                } )
                    .ConfigureAwait( false );

                await MediaCompletion( _stream, "startCaptureWithCompletionHandler:", hasError: true )
                    .ConfigureAwait( false );
            }
            catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
            {
                Fail( error );
            }
        }

        internal void Receive( nint sample, nint type )
        {
            if ( type != NativeNames.ScreenOutput || Volatile.Read( ref _stopping ) != 0 || Volatile.Read( ref _failed ) != 0 )
            {
                return;
            }

            WithPool( ( ) =>
            {
                if ( IsCompleteSample( sample ) && _writer?.Append( sample ) == true )
                {
                    _ready.TrySetResult( );
                }
            } );
        }

        private static bool IsCompleteSample( nint sample )
        {
            if ( sample == 0 || !SampleIsReady( sample ) )
            {
                return false;
            }

            var attachments = SampleAttachments( sample, create: false );
            if ( attachments == 0 || GetInteger( attachments, Sel( "count" ) ) == 0 )
            {
                return false;
            }

            var dictionary = GetAt( attachments, Sel( "objectAtIndex:" ), 0 );
            var key = System.Runtime.InteropServices.Marshal.ReadIntPtr( System.Runtime.InteropServices.NativeLibrary.GetExport( Framework.Value,
                "SCStreamFrameInfoStatus" ) );
            var status = GetAt( dictionary, Sel( "objectForKey:" ), key );

            return status != 0 && GetInteger( status, Sel( "integerValue" ) ) == NativeNames.FrameComplete;
        }

        private async Task PulseAsync( )
        {
            using var timer = new PeriodicTimer( TimeSpan.FromSeconds( NativeNames.StaticFrameSeconds ) );
            try
            {
                // The stop cancels this wait, so a start that never completes cannot hold the stop here either.
                await _start
                    .WaitAsync( _pulseStop.Token )
                    .ConfigureAwait( false );

                while ( !_pulseStop.IsCancellationRequested )
                {
                    await timer
                        .WaitForNextTickAsync( _pulseStop.Token )
                        .ConfigureAwait( false );

                    await OnMediaQueue( _queue, ( ) =>
                    {
                        if ( _geometry != ReadGeometry( _target.DisplayId ) )
                        {
                            throw new IOException( "The recording display was removed or its geometry changed." );
                        }

                        // Static screens still need timestamps and fragment boundaries for recoverability and full duration.
                        if ( Volatile.Read( ref _stopping ) == 0 && Volatile.Read( ref _failed ) == 0 )
                        {
                            _writer?.RepeatLastFrame( );
                        }
                    } )
                        .ConfigureAwait( false );
                }
            }
            catch ( OperationCanceledException ) when ( _pulseStop.IsCancellationRequested )
            {
            }
            catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
            {
                Fail( error );
            }
        }

        internal void Fail( Exception error )
        {
            if ( Volatile.Read( ref _stopping ) != 0 || Interlocked.Exchange( ref _failed, 1 ) != 0 )
            {
                return;
            }

            _ready.TrySetException( error );
            _ended( );
        }

        public Task StopAsync( )
        {
            lock ( _stopGate )
            {
                _stop ??= StopCoreAsync( );

                return _stop;
            }
        }

        private async Task StopCoreAsync( )
        {
            Interlocked.Exchange( ref _stopping, 1 );
            await _pulseStop
                .CancelAsync( )
                .ConfigureAwait( false );

            await MacRecordingFinalization
                .WaitBeforeStopAsync( _start, _pulse, TimeSpan.FromSeconds( MacRecordingFinalization.StartWaitSeconds ) )
                .ConfigureAwait( false );

            try
            {
                await MediaCompletion( _stream, "stopCaptureWithCompletionHandler:", hasError: true )
                    .ConfigureAwait( false );
            }
            catch ( IOException )
            {
                // An already terminated stream can refuse stop. The retained writer still needs finalization.
            }

            if ( _attached )
            {
                RemoveStreamOutput( _stream, Sel( "removeStreamOutput:type:error:" ), _observer, NativeNames.ScreenOutput, out _ );
            }

            try
            {
                await MacRecordingFinalization.FinishAsync( ( ) => _writer?.RepeatLastFrame( ),
                    ( ) => _writer?.FinishAsync( ) ?? Task.CompletedTask, action => OnMediaQueue( _queue, action ) )
                    .ConfigureAwait( false );
            }
            finally
            {
                await OnMediaQueue( _queue, ( ) => _writer?.Dispose( ) )
                    .ConfigureAwait( false );

                RecordingObservers.TryRemove( _observer, out _ );
                Release( _stream );
                Release( _observer );
                ReleaseQueue( _queue );
                _pulseStop.Dispose( );
                _ready.TrySetException( new IOException( "The stream stopped before an accepted video frame." ) );
            }
        }
    }
}
