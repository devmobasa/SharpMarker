using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using SharpMarker.Foundation;

namespace SharpMarker.Platform.Mac;

public sealed partial class MacScreenCaptureBackend
{
    // Public Clang Blocks ABI. The OS owns copied blocks and their independent managed roots until releasing them.
    internal static unsafe void WithBlock( Action<nint, nint> receive, Action<nint> invoke, Action<Exception> fail )
    {
        var context = GCHandle.Alloc( new Callback( receive, fail ) );
        var block = new NativeBlock
        {
            Isa = BlockMetadata.StackClass,
            Flags = NativeNames.BlockHasCopyDispose,
            Invoke = &Receive,
            Descriptor = BlockMetadata.Descriptor,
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

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static unsafe void Receive( NativeBlock* block, nint value, nint error )
    {
        var callback = ( Callback ) GCHandle.FromIntPtr( block->Context ).Target!;
        try
        {
            callback.Receive( value, error );
        }
        catch ( Exception failure ) when ( !FailureCause.IsOutOfMemory( failure ) )
        {
            callback.Fail( failure );
        }
    }

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static unsafe void CopyContext( NativeBlock* destination, NativeBlock* source )
    {
        destination->Context = GCHandle.ToIntPtr( GCHandle.Alloc( GCHandle.FromIntPtr( source->Context ).Target ) );
    }

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static unsafe void DisposeContext( NativeBlock* block ) => GCHandle.FromIntPtr( block->Context ).Free( );

    private sealed record Callback( Action<nint, nint> Receive, Action<Exception> Fail );

    private static class BlockMetadata
    {
        // Process-lifetime ABI metadata, independent of an operation's callbacks and cancellation.
        internal static readonly nint StackClass = NativeLibrary.GetExport( NativeLibrary.Load( NativeNames.System ), "_NSConcreteStackBlock" );

        internal static readonly nint Descriptor = CreateDescriptor( );

        private static unsafe nint CreateDescriptor( )
        {
            var descriptor = ( BlockDescriptor* ) NativeMemory.AllocZeroed( ( nuint ) sizeof( BlockDescriptor ) );
            *descriptor = new( ) { Size = ( nuint ) sizeof( NativeBlock ), Copy = &CopyContext, Dispose = &DisposeContext };

            return ( nint ) descriptor;
        }
    }

    [StructLayout( LayoutKind.Sequential )]
    private unsafe struct NativeBlock
    {
        internal nint Isa;

        internal int Flags;

        internal int Reserved;

        internal delegate* unmanaged[Cdecl]< NativeBlock*, nint, nint, void > Invoke;

        internal nint Descriptor;

        internal nint Context;
    }

    [StructLayout( LayoutKind.Sequential )]
    private unsafe struct BlockDescriptor
    {
        internal nuint Reserved;

        internal nuint Size;

        internal delegate* unmanaged[Cdecl]< NativeBlock*, NativeBlock*, void > Copy;

        internal delegate* unmanaged[Cdecl]< NativeBlock*, void > Dispose;
    }
}
