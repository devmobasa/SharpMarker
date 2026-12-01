using global::Wayland;
using Microsoft.Extensions.Logging;
using XdgShell;

namespace SharpMarker.Platform.Wayland;

internal sealed class XdgShellAdapter( ILogger logger, bool isGnomeDesktop, string? activationToken, string appId = ProtocolNames.AppId )
    : IWaylandShellAdapter
{
    private XdgSurface? _xdgSurface;

    private XdgToplevel? _xdgToplevel;

    private WaylandConnection.OutputHost? _targetOutput;

    private int _pendingWidth;

    private int _pendingHeight;

    public string ProtocolName => ProtocolNames.XdgShell;

    public bool SupportsKeyboardClaim => false;

    public bool RequiresFocusConfirmation => isGnomeDesktop;

    public bool TryAssignRole( WaylandConnection connection, WaylandConnection.OutputHost? targetOutput, WlSurface surface, IWaylandShellEvents events )
    {
        var token = activationToken;
        activationToken = null;
        if ( connection.XdgWmBase is null )
        {
            logger.LogWarning( "The compositor does not advertise xdg_wm_base." );

            return false;
        }

        _xdgSurface = connection.XdgWmBase.GetBoundXdgSurface( surface );
        if ( _xdgSurface is null )
        {
            logger.LogWarning( "xdg_wm_base.get_xdg_surface returned null." );

            return false;
        }

        _xdgSurface.Events = new XdgSurfaceEvents( this, events );
        _xdgToplevel = _xdgSurface.GetBoundToplevel( );
        if ( _xdgToplevel is null )
        {
            logger.LogWarning( "Failed to create an xdg_toplevel role." );

            return false;
        }

        _xdgToplevel.Events = new XdgToplevelEvents( this, events );
        _targetOutput = targetOutput;
        if ( isGnomeDesktop )
        {
            logger.LogInformation( "Using a maximized XDG toplevel on GNOME's compositor-selected output." );
        }
        else
        {
            logger.LogDebug( "Requesting an XDG fullscreen overlay on the selected output." );
        }

        SendRoleState( _xdgToplevel );
        if ( token is not null )
        {
            if ( connection.XdgActivation is null )
            {
                logger.LogWarning( "An XDG activation token was supplied, but the compositor does not advertise xdg_activation_v1." );
            }
            else
            {
                connection.XdgActivation.Activate( token, surface );
            }
        }

        return true;
    }

    /// <summary>A toplevel gives up the keyboard when it is unmapped; nothing to send.</summary>
    public void ReleaseKeyboard( )
    {
    }

    public void PrepareRemap( )
    {
        if ( _xdgToplevel is not null )
        {
            SendRoleState( _xdgToplevel );
        }
    }

    /// <summary>A toplevel does not ask for the keyboard exclusively; nothing to send.</summary>
    public void ShareKeyboard( )
    {
    }

    /// <summary>A toplevel cannot ask for the keyboard exclusively; passthrough is layer-shell only.</summary>
    public void ClaimKeyboard( )
    {
    }

    public void AcknowledgeConfigure( uint serial, int width, int height )
    {
        if ( _xdgSurface is null )
        {
            return;
        }

        if ( width > 0 && height > 0 )
        {
            _xdgSurface.SetWindowGeometry( 0, 0, width, height );
        }

        _xdgSurface.AckConfigure( serial );
    }

    public void Dispose( )
    {
        try
        {
            _xdgToplevel?.Destroy( );
        }
        catch ( Exception ex )
        {
            logger.LogDebug( ex, "Failed to destroy the XDG toplevel cleanly." );
        }
        finally
        {
            _xdgToplevel = null;
        }

        try
        {
            _xdgSurface?.Destroy( );
        }
        catch ( Exception ex )
        {
            logger.LogDebug( ex, "Failed to destroy the XDG surface cleanly." );
        }
        finally
        {
            _xdgSurface = null;
        }
    }

    /// <summary>The toplevel's identity and its maximized or fullscreen state, which unmapping discards.</summary>
    private void SendRoleState( XdgToplevel toplevel )
    {
        toplevel.SetAppId( appId );
        toplevel.SetTitle( "Wayscriber" );
        if ( isGnomeDesktop )
        {
            toplevel.SetMaximized( );
        }
        else
        {
            // An output unplugged since the role was assigned has released its proxy: fullscreen then goes where the compositor puts it.
            toplevel.SetFullscreen( _targetOutput is { IsRemoved: false } target ? target.Output : null );
        }
    }

    private sealed class XdgSurfaceEvents( XdgShellAdapter owner, IWaylandShellEvents events ) : XdgSurface.IEvents
    {
        public void OnConfigure( uint serial )
        {
            events.OnConfigured( serial, ( uint ) Math.Max( 0, owner._pendingWidth ), ( uint ) Math.Max( 0, owner._pendingHeight ) );
            owner._pendingWidth = 0;
            owner._pendingHeight = 0;
        }
    }

    private sealed class XdgToplevelEvents( XdgShellAdapter owner, IWaylandShellEvents events ) : XdgToplevel.IEvents
    {
        public void OnConfigure( int width, int height, ReadOnlySpan<XdgToplevel.StateEnum> states )
        {
            if ( width > 0 )
            {
                owner._pendingWidth = width;
            }

            if ( height > 0 )
            {
                owner._pendingHeight = height;
            }
        }

        public void OnClose( )
        {
            events.OnClosed( );
        }

        public void OnConfigureBounds( int width, int height )
        {
        }

        public void OnWmCapabilities( ReadOnlySpan<XdgToplevel.WmCapabilitiesEnum> capabilities )
        {
        }
    }
}
