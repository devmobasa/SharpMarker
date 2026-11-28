using global::Wayland;
using Microsoft.Extensions.Logging;
using WlrLayerShellUnstable;

namespace SharpMarker.Platform.Wayland;

internal sealed class LayerShellAdapter( ILogger logger, string surfaceNamespace = ProtocolNames.AppId ) : IWaylandShellAdapter
{
    private ZwlrLayerSurfaceV1? _layerSurface;

    public string ProtocolName => ProtocolNames.LayerShell;

    public bool SupportsKeyboardClaim => true;

    public bool RequiresFocusConfirmation => false;

    public bool TryAssignRole( WaylandConnection connection, WaylandConnection.OutputHost? targetOutput, WlSurface surface, IWaylandShellEvents events )
    {
        if ( connection.LayerShell is null )
        {
            logger.LogWarning( "The compositor does not advertise zwlr_layer_shell_v1." );

            return false;
        }

        _layerSurface = connection.LayerShell.GetBoundLayerSurface( surface, targetOutput?.Output, ZwlrLayerShellV1.LayerEnum.Overlay, surfaceNamespace );
        if ( _layerSurface is null )
        {
            logger.LogWarning( "Failed to create layer-shell surface." );

            return false;
        }

        _layerSurface.Events = new LayerSurfaceEvents( events );
        SendRoleState( _layerSurface );

        return true;
    }

    public void ReleaseKeyboard( ) => _layerSurface?.SetKeyboardInteractivity( ZwlrLayerSurfaceV1.KeyboardInteractivityEnum.None );

    public void PrepareRemap( )
    {
        if ( _layerSurface is not null )
        {
            SendRoleState( _layerSurface );
            _layerSurface.SetKeyboardInteractivity( ZwlrLayerSurfaceV1.KeyboardInteractivityEnum.Exclusive );
        }
    }

    public void ShareKeyboard( ) => _layerSurface?.SetKeyboardInteractivity( _layerSurface.Version >= 4
        ? ZwlrLayerSurfaceV1.KeyboardInteractivityEnum.OnDemand
        : ZwlrLayerSurfaceV1.KeyboardInteractivityEnum.Exclusive );

    public void ClaimKeyboard( ) => _layerSurface?.SetKeyboardInteractivity( ZwlrLayerSurfaceV1.KeyboardInteractivityEnum.Exclusive );

    private static void SendRoleState( ZwlrLayerSurfaceV1 layerSurface )
    {
        layerSurface.SetKeyboardInteractivity( layerSurface.Version >= 4
            ? ZwlrLayerSurfaceV1.KeyboardInteractivityEnum.OnDemand
            : ZwlrLayerSurfaceV1.KeyboardInteractivityEnum.Exclusive );

        layerSurface.SetExclusiveZone( -1 );
        layerSurface.SetAnchor( ZwlrLayerSurfaceV1.AnchorEnum.Top |
                                ZwlrLayerSurfaceV1.AnchorEnum.Bottom |
                                ZwlrLayerSurfaceV1.AnchorEnum.Left |
                                ZwlrLayerSurfaceV1.AnchorEnum.Right );

        layerSurface.SetSize( 0, 0 );
    }

    public void AcknowledgeConfigure( uint serial, int width, int height )
    {
        _layerSurface?.AckConfigure( serial );
    }

    public void Dispose( )
    {
        try
        {
            _layerSurface?.Destroy( );
        }
        catch ( Exception ex )
        {
            logger.LogDebug( ex, "Failed to destroy the layer-shell role cleanly." );
        }
        finally
        {
            _layerSurface = null;
        }
    }

    private sealed class LayerSurfaceEvents( IWaylandShellEvents events ) : ZwlrLayerSurfaceV1.IEvents
    {
        public void OnConfigure( uint serial, uint width, uint height )
        {
            events.OnConfigured( serial, width, height );
        }

        public void OnClosed( )
        {
            events.OnClosed( );
        }
    }
}
