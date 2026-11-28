namespace SharpMarker.Platform.Mac;

public sealed partial class MacScreenCaptureBackend
{
    /// <summary>Queue-confined writer. Samples are borrowed synchronously; backpressure drops a frame instead of retaining native buffers.</summary>
    internal sealed class RecordingWriter : IDisposable
    {
        private nint _writer;

        private nint _input;

        private bool _started;

        private bool _finished;

        private readonly int _width;

        private readonly int _height;

        private MediaTime _last;

        private MediaTime _sourceStart;

        private MediaTime _hostStart;

        private nint _lastSample;

        internal RecordingWriter( string path, int width, int height )
        {
            _width = width;
            _height = height;

            try
            {
                WithPool( ( ) => Initialize( path ) );
            }
            catch
            {
                Dispose( );

                throw;
            }
        }

        private void Initialize( string path )
        {
            _ = MediaFramework.Value;
            if ( _width <= 0 || _height <= 0 )
            {
                throw new IOException( "The recording display dimensions are invalid." );
            }

            _writer = InitWriter( Get( Class( "AVAssetWriter" ), Sel( "alloc" ) ), Sel( "initWithURL:fileType:error:" ), FileUrl( path ),
                MediaSymbol( "AVFileTypeMPEG4" ), out var error );
            if ( _writer == 0 || error != 0 )
            {
                throw new IOException( "The native video file could not be created." );
            }

            // video settings
            var settings = Get( Class( "NSMutableDictionary" ), Sel( "dictionary" ) );
            SetDictionary( settings, Sel( "setObject:forKey:" ), MediaSymbol( "AVVideoCodecTypeH264" ), MediaSymbol( "AVVideoCodecKey" ) );
            SetNumber( settings, "AVVideoWidthKey", _width );
            SetNumber( settings, "AVVideoHeightKey", _height );

            // key frames
            var compression = Get( Class( "NSMutableDictionary" ), Sel( "dictionary" ) );
            SetNumber( compression, "AVVideoMaxKeyFrameIntervalKey", NativeNames.KeyFrameIntervalFrames );
            SetNumber( compression, "AVVideoExpectedSourceFrameRateKey", NativeNames.FramesPerSecond );

            SetDictionary( settings, Sel( "setObject:forKey:" ), compression, MediaSymbol( "AVVideoCompressionPropertiesKey" ) );

            // video input
            _input = InitInput( Get( Class( "AVAssetWriterInput" ), Sel( "alloc" ) ), Sel( "initWithMediaType:outputSettings:" ),
                MediaSymbol( "AVMediaTypeVideo" ), settings );
            if ( _input == 0 || !BooleanArgument( _writer, Sel( "canAddInput:" ), _input ) )
            {
                throw MediaFailure( _writer );
            }

            SetBoolean( _input, Sel( "setExpectsMediaDataInRealTime:" ), 1 );

            SendObject( _writer, Sel( "addInput:" ), _input );

            SetTime( _writer, Sel( "setMovieFragmentInterval:" ), new( NativeNames.FragmentSeconds, 1 ) );
            SetTime( _writer, Sel( "setInitialMovieFragmentInterval:" ), new( NativeNames.FragmentSeconds, 1 ) );
            if ( !GetBoolean( _writer, Sel( "startWriting" ) ) )
            {
                throw MediaFailure( _writer );
            }
        }

        private static void SetNumber( nint settings, string key, int value )
        {
            var number = GetAt( Class( "NSNumber" ), Sel( "numberWithInt:" ), value );
            SetDictionary( settings, Sel( "setObject:forKey:" ), number, MediaSymbol( key ) );
        }

        internal bool CanAcceptFrame
        {
            get
            {
                EnsureWriting( );

                return GetBoolean( _input, Sel( "isReadyForMoreMediaData" ) );
            }
        }

        internal bool Append( nint sample )
        {
            if ( sample == 0 || !SampleIsReady( sample ) )
            {
                return false;
            }

            var image = SampleImage( sample );
            if ( image == 0 )
            {
                return false;
            }

            if ( PixelWidth( image ) != ( nuint ) _width || PixelHeight( image ) != ( nuint ) _height )
            {
                throw new IOException( "The recording display geometry changed." );
            }

            var timestamp = SampleTimestamp( sample );
            if ( !IsNumericTime( timestamp ) || _started && CompareTime( timestamp, _last ) <= 0 || !CanAcceptFrame )
            {
                return false;
            }

            if ( !_started )
            {
                SetTime( _writer, Sel( "startSessionAtSourceTime:" ), timestamp );
                _sourceStart = timestamp;
                _hostStart = HostTime( HostClock( ) );
                _started = true;
            }

            if ( !BooleanArgument( _input, Sel( "appendSampleBuffer:" ), sample ) )
            {
                throw MediaFailure( _writer );
            }

            _last = timestamp;
            if ( _lastSample != 0 )
            {
                ReleaseCf( _lastSample );
            }

            _lastSample = RetainCf( sample );

            return true;
        }

        internal void RepeatLastFrame( )
        {
            if ( !_started || _finished || !CanAcceptFrame )
            {
                return;
            }

            var elapsed = SubtractTime( HostTime( HostClock( ) ), _hostStart );
            var timing = new SampleTiming( new( 1, NativeNames.FramesPerSecond ), AddTime( _sourceStart, elapsed ), default );
            if ( CopySampleTiming( 0, _lastSample, 1, in timing, out var copy ) != 0 )
            {
                throw new IOException( "The recording's final frame could not be timestamped." );
            }

            try
            {
                Append( copy );
            }
            finally
            {
                ReleaseCf( copy );
            }
        }

        private static bool IsNumericTime( MediaTime value ) => value.Scale > 0 && (value.Flags & NativeNames.TimeValidityMask) == 1;

        private void EnsureWriting( )
        {
            if ( _finished || _writer == 0 || GetInteger( _writer, Sel( "status" ) ) != NativeNames.WriterWriting )
            {
                throw MediaFailure( _writer );
            }
        }

        internal async Task FinishAsync( )
        {
            if ( _finished )
            {
                return;
            }

            _finished = true;
            if ( !_started )
            {
                MacRecordingFinalization.CancelEmptyTake( _lastSample != 0, ( ) => Send( _writer, Sel( "cancelWriting" ) ) );

                return;
            }

            var completion = Task.CompletedTask;
            WithPool( ( ) =>
            {
                Send( _input, Sel( "markAsFinished" ) );
                completion = MediaCompletion( _writer, "finishWritingWithCompletionHandler:", hasError: false );
            } );

            await completion
                .ConfigureAwait( false );

            if ( GetInteger( _writer, Sel( "status" ) ) != NativeNames.WriterCompleted )
            {
                throw MediaFailure( _writer );
            }
        }

        public void Dispose( )
        {
            if ( _writer != 0 && !_finished && GetInteger( _writer, Sel( "status" ) ) == NativeNames.WriterWriting )
            {
                MacRecordingFinalization.CancelEmptyTake( _lastSample != 0, ( ) => Send( _writer, Sel( "cancelWriting" ) ) );
            }

            Release( _input );
            Release( _writer );
            if ( _lastSample != 0 )
            {
                ReleaseCf( _lastSample );
                _lastSample = 0;
            }

            _input = 0;
            _writer = 0;
        }
    }
}
