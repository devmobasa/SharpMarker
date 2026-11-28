using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace SharpMarker.DesktopPreview;

internal sealed unsafe partial class MacWorkspaceNotifications
{
    // Public Clang Blocks ABI: a copied notification block owns its GCHandle through the copy/dispose helpers.
    // Descriptor/isa are process-lifetime ABI metadata, not an observer or a per-registration managed root.
    private static readonly nint StackBlockClass = NativeLibrary.GetExport( NativeLibrary.Load( NativeNames.System ), "_NSConcreteStackBlock" );

    private static readonly nint Descriptor = CreateDescriptor( );

    private static NativeBlock CreateBlock( nint context ) => new( )
    {
        Isa = StackBlockClass,
        Flags = NativeNames.BlockHasCopyDispose,
        Invoke = &Receive,
        Descriptor = Descriptor,
        Context = context
    };

    private static nint CreateDescriptor( )
    {
        var descriptor = ( BlockDescriptor* ) NativeMemory.Alloc( ( nuint ) sizeof( BlockDescriptor ) );
        *descriptor = new( ) { Size = ( nuint ) sizeof( NativeBlock ), Copy = &CopyContext, Dispose = &DisposeContext };

        return ( nint ) descriptor;
    }

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static void CopyContext( NativeBlock* destination, NativeBlock* source )
    {
        var callback = GCHandle.FromIntPtr( source->Context ).Target;
        destination->Context = GCHandle.ToIntPtr( GCHandle.Alloc( callback ) );
    }

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static void DisposeContext( NativeBlock* block ) => GCHandle.FromIntPtr( block->Context ).Free( );

    [UnmanagedCallersOnly( CallConvs = [typeof( CallConvCdecl )] )]
    private static void Receive( NativeBlock* block, nint notification )
    {
        try
        {
            var callback = ( WorkspaceCallback ) GCHandle.FromIntPtr( block->Context ).Target!;
            callback.Publish( callback.Signal );
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( $"Workspace lifecycle notification failed: {error}" );
        }
    }

    [StructLayout( LayoutKind.Sequential )]
    private struct NativeBlock
    {
        internal nint Isa;

        internal int Flags;

        internal int Reserved;

        internal delegate* unmanaged[Cdecl]< NativeBlock*, nint, void > Invoke;

        internal nint Descriptor;

        internal nint Context;
    }

    [StructLayout( LayoutKind.Sequential )]
    private struct BlockDescriptor
    {
        internal nuint Reserved;

        internal nuint Size;

        internal delegate* unmanaged[Cdecl]< NativeBlock*, NativeBlock*, void > Copy;

        internal delegate* unmanaged[Cdecl]< NativeBlock*, void > Dispose;
    }
}
