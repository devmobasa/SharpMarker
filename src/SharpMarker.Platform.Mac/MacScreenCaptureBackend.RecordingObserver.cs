using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SharpMarker.Foundation;

namespace SharpMarker.Platform.Mac;

public sealed partial class MacScreenCaptureBackend
{
    private static readonly ConcurrentDictionary<nint, RecordingStream> RecordingObservers = new( );

    private static readonly Lazy<nint> ObserverClass = new( CreateObserverClass );

    private static unsafe nint CreateObserverClass( )
    {
        var type = AllocateClass( Class( "NSObject" ), NativeNames.RecordingObserver, 0 );
        var sample = ( nint ) ( delegate* unmanaged[Cdecl]< nint, nint, nint, nint, nint, void > ) &ReceiveRecordingSample;
        var stopped = ( nint ) ( delegate* unmanaged[Cdecl]< nint, nint, nint, nint, void > ) &RecordingStreamStopped;
        if ( type == 0 || !AddMethod( type, Sel( "stream:didOutputSampleBuffer:ofType:" ), sample, "v@:@@q" ) ||
             !AddMethod( type, Sel( "stream:didStopWithError:" ), stopped, "v@:@@" ) ||
             !AddProtocol( type, GetProtocol( "SCStreamOutput" ) ) || !AddProtocol( type, GetProtocol( "SCStreamDelegate" ) ) )
        {
            throw new InvalidOperationException( "The public ScreenCaptureKit callback class could not be registered." );
        }

        RegisterClass( type );

        return type;
    }

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static void ReceiveRecordingSample( nint self, nint selector, nint stream, nint sample, nint type )
    {
        if ( !RecordingObservers.TryGetValue( self, out var recording ) )
        {
            return;
        }

        try
        {
            recording.Receive( sample, type );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            recording.Fail( error );
        }
    }

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static void RecordingStreamStopped( nint self, nint selector, nint stream, nint error )
    {
        if ( RecordingObservers.TryGetValue( self, out var recording ) )
        {
            try
            {
                recording.Fail( new IOException( "ScreenCaptureKit stopped the recording stream." ) );
            }
            catch ( Exception failure ) when ( !FailureCause.IsOutOfMemory( failure ) )
            {
                Console.Error.WriteLine( "Recording stop delivery failed: " + failure.Message );
            }
        }
    }
}
