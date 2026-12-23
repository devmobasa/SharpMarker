using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SharpMarker.Foundation;

namespace SharpMarker.Platform.Mac;

public sealed partial class MacScreenCaptureBackend
{
    // The three native signatures are distinct: error completion, void completion and a dispatch block.
    private static Task MediaCompletion( nint owner, string selector, bool hasError )
    {
        var done = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        WithMediaBlock( error =>
        {
            if ( error == 0 )
            {
                done.TrySetResult( );
            }
            else
            {
                done.TrySetException( new IOException( "ScreenCaptureKit could not start or stop the stream." ) );
            }
        }, block => SendObject( owner, Sel( selector ), block ), hasError );

        return done.Task;
    }

    private static Task OnMediaQueue( nint queue, Action action )
    {
        var done = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        WithMediaBlock( _ =>
        {
            try
            {
                WithPool( action );
                done.TrySetResult( );
            }
            catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
            {
                done.TrySetException( error );
            }
        }, block => DispatchAsync( queue, block ), hasError: false );

        return done.Task;
    }

    private static unsafe void WithMediaBlock( Action<nint> callback, Action<nint> invoke, bool hasError )
    {
        var context = GCHandle.Alloc( callback );
        var block = new MediaBlock
        {
            Isa = BlockMetadata.StackClass,
            Flags = NativeNames.BlockHasCopyDispose,
            Invoke = MediaCallback( hasError ),
            Descriptor = MediaBlockMetadata.Descriptor,
            Context = GCHandle.ToIntPtr( context )
        };
        try
        {
            invoke( ( nint ) (&block) );
        }
        finally
        {
            context.Free( );
        }
    }

    private static unsafe nint MediaCallback( bool hasError )
    {
        if ( hasError )
        {
            return ( nint ) ( delegate* unmanaged[Cdecl]< MediaBlock*, nint, void > ) &ReceiveMediaError;
        }

        return ( nint ) ( delegate* unmanaged[Cdecl]< MediaBlock*, void > ) &ReceiveMediaVoid;
    }

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static unsafe void ReceiveMediaError( MediaBlock* block, nint error ) => InvokeMediaBlock( block, error );

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static unsafe void ReceiveMediaVoid( MediaBlock* block ) => InvokeMediaBlock( block, 0 );

    private static unsafe void InvokeMediaBlock( MediaBlock* block, nint error )
    {
        try
        {
            var callback = ( Action<nint> ) GCHandle.FromIntPtr( block->Context ).Target!;
            callback( error );
        }
        catch ( Exception failure ) when ( !FailureCause.IsOutOfMemory( failure ) )
        {
            Console.Error.WriteLine( "Native media completion failed: " + failure.Message );
        }
    }

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static unsafe void CopyMediaContext( MediaBlock* destination, MediaBlock* source )
    {
        destination->Context = GCHandle.ToIntPtr( GCHandle.Alloc( GCHandle.FromIntPtr( source->Context ).Target ) );
    }

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static unsafe void DisposeMediaContext( MediaBlock* block ) => GCHandle.FromIntPtr( block->Context ).Free( );

    private static class MediaBlockMetadata
    {
        internal static readonly nint Descriptor = Create( );

        private static unsafe nint Create( )
        {
            var descriptor = ( MediaBlockDescriptor* ) NativeMemory.AllocZeroed( ( nuint ) sizeof( MediaBlockDescriptor ) );
            *descriptor = new( )
            {
                Size = ( nuint ) sizeof( MediaBlock ),
                Copy = &CopyMediaContext,
                Dispose = &DisposeMediaContext
            };

            return ( nint ) descriptor;
        }
    }

    [StructLayout( LayoutKind.Sequential )]
    private unsafe struct MediaBlockDescriptor
    {
        internal nuint Reserved;

        internal nuint Size;

        internal delegate* unmanaged[Cdecl]< MediaBlock*, MediaBlock*, void > Copy;

        internal delegate* unmanaged[Cdecl]< MediaBlock*, void > Dispose;
    }

    [StructLayout( LayoutKind.Sequential )]
    private struct MediaBlock
    {
        internal nint Isa;

        internal int Flags;

        internal int Reserved;

        internal nint Invoke;

        internal nint Descriptor;

        internal nint Context;
    }
}
