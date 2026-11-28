using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using global::Wayland;
using global::Wayland.SourceGenerator;

namespace SharpMarker.Platform.Wayland;

internal static class WaylandRegistryExtensions
{
    internal static unsafe T BindGlobal<T>( this WlRegistry registry, uint name, uint advertisedVersion, IBindFactory<T> factory ) where T : WlProxy
    {
        ArgumentNullException.ThrowIfNull( registry );
        ArgumentNullException.ThrowIfNull( factory );

        var interfacePtr = factory.GetInterface( );
        if ( interfacePtr is null )
        {
            throw new WaylandException( $"Factory {factory.GetType( ).Name} did not expose a Wayland interface pointer." );
        }

        var targetVersion = ( uint ) Math.Min( advertisedVersion, Math.Max( 1, interfacePtr->Version ) );
        var interfaceName = Marshal.PtrToStringAnsi( interfacePtr->Name ) ?? typeof( T ).Name;

        using Utf8Buffer interfaceBuffer = new Utf8Buffer( interfaceName );
        WlArgument* args = stackalloc WlArgument[] { name, interfaceBuffer, targetVersion, WlArgument.NewId };

        ref var interfaceRef = ref Unsafe.AsRef<WlInterface>( interfacePtr );
        var handle = LibWayland.wl_proxy_marshal_array_constructor_versioned( registry.Handle, 0, args, ref interfaceRef, targetVersion );

        if ( handle == IntPtr.Zero )
        {
            throw new WaylandException( $"Failed to bind interface {interfaceName}." );
        }

        return factory.Create( handle, ( int ) targetVersion );
    }
}
