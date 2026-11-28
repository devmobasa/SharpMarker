using Wayland;
using Wayland.SourceGenerator;

namespace SharpMarker.Proofs.Spikes;

/// <summary>Owns a fixture's explicit connection and registry; refuses sockets outside the owned runtime.</summary>
internal sealed unsafe class PrivateWayland : IDisposable
{
    private readonly IntPtr _display;

    public WlRegistry Registry { get; }

    public PrivateWayland( string socket, WlRegistry.IEvents events )
    {
        var runtime = Environment.GetEnvironmentVariable( EnvironmentNames.XDGRUNTIMEDIR );
        Proof.Require(
            runtime is not null &&
            Path.IsPathFullyQualified( socket ) &&
            Path.GetDirectoryName( socket ) == runtime &&
            !string.IsNullOrEmpty( Environment.GetEnvironmentVariable( SharpMarker.Tooling.OwnedSessions.TokenVariable ) ),
            "The fixture requires an owned private compositor socket." );

        _display = LibWayland.wl_display_connect( socket );
        Proof.Require( _display != IntPtr.Zero, "The fixture could not connect to the private compositor." );
        try
        {
            WlArgument* arguments = stackalloc WlArgument[] { WlArgument.NewId };
            var handle = LibWayland.wl_proxy_marshal_array_constructor_versioned( _display, 1, arguments, ref WlRegistry.WlInterface, 1 );
            Proof.Require( handle != IntPtr.Zero, "The fixture could not create a private registry." );
            Registry = new WlRegistry( handle, 1 ) { Events = events };
        }
        catch
        {
            LibWayland.wl_display_disconnect( _display );

            throw;
        }
    }

    public void Roundtrip( ) => Proof.Require( LibWayland.CompleteDispatch( LibWayland.wl_display_roundtrip( _display ) ) >= 0,
        "The fixture lost its private compositor." );

    public void Dispose( )
    {
        Registry.DestroyProxy( );
        LibWayland.wl_display_disconnect( _display );
    }
}
