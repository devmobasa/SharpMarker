using System.Linq;
using CursorShape;
using ExtImageCaptureSource;
using ExtImageCopyCapture;
using FractionalScale;
using global::PresentationTime;
using global::Wayland;
using Microsoft.Extensions.Logging;
using TextInputUnstable;
using Viewporter;
using WlrLayerShellUnstable;
using WlrScreencopyUnstable;
using XdgActivation;
using XdgOutputUnstable;
using XdgShell;

namespace Wayscriber.Platform.Wayland;

internal sealed partial class WaylandConnection
{
    public static bool TryCreate( ILogger logger, out WaylandConnection? connection, out string? error ) =>
        TryCreate( logger, null, out connection, out error );

    /// <param name = "logger">Receives connection and global-binding diagnostics.</param>
    /// <param name = "displayName">
    /// A display socket name or absolute socket path; <see langword="null"/> uses <c>WAYLAND_DISPLAY</c>.
    /// </param>
    /// <param name = "connection">The connection, when one was made.</param>
    /// <param name = "error">Why no connection was made.</param>
    internal static bool TryCreate( ILogger logger, string? displayName, out WaylandConnection? connection, out string? error )
    {
        connection = null;
        error = null;
        WaylandDisplay? display = null;
        try
        {
            display = WaylandDisplay.Connect( displayName, logger );
            var registry = display.CreateRegistry( );
            connection = new WaylandConnection( display, registry, logger );

            return true;
        }
        catch ( WaylandException ex )
        {
            error = ex.Message;
            logger.LogDebug( ex, "Failed to connect to Wayland display." );

            return false;
        }
        finally
        {
            if ( connection is null )
            {
                display?.Dispose( );
            }
        }
    }

    public bool Initialize( bool tablet = false, FingerDrawingMode fingerDrawing = FingerDrawingMode.UnlessPenNearby ) =>
        Initialize( tablet, fingerDrawing, false, out _ );

    public bool Initialize( bool tablet, FingerDrawingMode fingerDrawing, bool scrollPassthrough, out PointerInjector? pointerInjector )
    {
        pointerInjector = null;
        _tabletEnabled = tablet;
        FingerDrawing = fingerDrawing;
        var candidates = scrollPassthrough ? new PointerInjectorCandidates( ) : null;
        _registry.Events = new RegistryListener( this, candidates );

        // Roundtrip to receive initial globals.
        RoundtripOrThrow( );
        RoundtripOrThrow( ); // Receive binds and output metadata even when no output was announced first.
        LogCommittedOutputs( );
        var capabilities = Capabilities;
        if ( capabilities is { HasCompositor: false } or { HasShm: false } )
        {
            _logger.LogWarning( "Missing required Wayland globals: compositor:{HasCompositor} shm:{HasShm}.", capabilities.HasCompositor, capabilities.HasShm );

            return false;
        }

        if ( !capabilities.SupportsOverlayProtocol )
        {
            _logger.LogWarning( "No supported overlay protocol advertised: layer-shell:{HasLayerShell} xdg-shell:{HasXdgShell}.", capabilities.HasLayerShell,
                capabilities.HasXdgShell );

            return false;
        }

        if ( candidates is not null )
        {
            pointerInjector = PointerInjector.Bind( _registry, candidates, _logger );
            if ( pointerInjector is not null )
            {
                RoundtripOrThrow( );
            }
        }

        _logger.LogDebug( "Wayland capabilities: layer-shell:{HasLayerShell}(v{LayerVersion}) xdg-shell:{HasXdgShell}(v{XdgVersion}).",
            capabilities.HasLayerShell, capabilities.LayerShellVersion, capabilities.HasXdgShell, capabilities.XdgShellVersion );

        return true;
    }

    /// <summary>A dead connection announces nothing, which must not pass for a compositor without the globals.</summary>
    private void RoundtripOrThrow( )
    {
        if ( Display.Roundtrip( ) < 0 )
        {
            throw Display.Lost( "Wayland roundtrip failed." );
        }
    }

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        foreach ( var output in _outputs.Values )
        {
            // Release handles the protocol errors a destroyed proxy can raise, and logs them.
            output.Release( );
        }

        ReleaseXdgOutputManager( );
        ReleaseSeat( );
        try
        {
            if ( LayerShell is { Version: >= 3 } )
            {
                LayerShell.Destroy( );
            }
            else
            {
                LayerShell?.DestroyProxy( );
            }
        }
        catch ( WaylandException error )
        {
            _logger.LogWarning( error, "Wayland proxy cleanup failed." );
        }

        try
        {
            XdgActivation?.Destroy( );
        }
        catch ( WaylandException error )
        {
            _logger.LogWarning( error, "Wayland proxy cleanup failed." );
        }

        try
        {
            XdgWmBase?.Destroy( );
        }
        catch ( WaylandException error )
        {
            _logger.LogWarning( error, "Wayland proxy cleanup failed." );
        }

        ReleasePointerGestures( );
        Tablets?.Destroy( );
        CursorShapes?.Destroy( );
        TextInputs?.Destroy( );
        FractionalScales?.Destroy( );
        Viewporter?.Destroy( );
        Presentation?.Destroy( );
        CopyCapture?.Destroy( );
        OutputCaptureSources?.Destroy( );
        Screencopy?.Destroy( );
        Compositor?.DestroyProxy( );
        Shm?.DestroyProxy( );
        _registry.DestroyProxy( );
        Display.Disconnect( );
    }

    private void ReleasePointerGestures( )
    {
        var gestures = PointerGestures;
        PointerGestures = null;
        _pointerGesturesName = null;
        SeatChanged?.Invoke( );
        if ( gestures is { Version: >= PointerGesturesReleaseVersion } )
        {
            gestures.Release( );
        }
        else
        {
            gestures?.DestroyProxy( );
        }
    }

    private void BindXdgOutputManager( uint name, uint version )
    {
        if ( version < RequiredXdgOutputVersion )
        {
            // v1/v2 commit separately through xdg_output.done; exports use buffer resolution.
            _logger.LogDebug( "Ignoring zxdg_output_manager_v1 v{Version}; v{Required} is required.", version, RequiredXdgOutputVersion );

            return;
        }

        ReleaseXdgOutputManager( );
        var manager = _registry.BindGlobal( name, RequiredXdgOutputVersion, ZxdgOutputManagerV1.BindFactory );
        _xdgOutputManager = manager;
        _xdgOutputManagerName = name;

        // Outputs announced before the manager receive their xdg-output now.
        foreach ( var output in _outputs.Values )
        {
            output.AttachXdgOutput( manager );
        }
    }

    /// <summary>
    /// Destroys the current manager. The protocol keeps xdg_output objects it created valid, so
    /// each is released with its wl_output rather than here.
    /// </summary>
    private void ReleaseXdgOutputManager( )
    {
        if ( _xdgOutputManager is not { } manager )
        {
            return;
        }

        _xdgOutputManager = null;
        _xdgOutputManagerName = null;
        try
        {
            manager.Destroy( );
        }
        catch ( WaylandException ex )
        {
            _logger.LogDebug( ex, "Failed to destroy zxdg_output_manager_v1." );
        }
    }

    private void LogCommittedOutputs( )
    {
        if ( !_logger.IsEnabled( LogLevel.Debug ) )
        {
            return;
        }

        foreach ( var output in _outputs.Values )
        {
            _logger.LogDebug( "Output {GlobalId} committed geometry: {Geometry} (wl_output v{Version}, xdg-output {XdgOutput}).", output.GlobalId,
                output.Committed?.ToString( ) ?? "none", output.Output.Version, output.HasXdgOutput ? "v3" : "absent" );
        }
    }

    private void BindSeat( uint name, uint version )
    {
        ReleaseSeat( );
        Seat = _registry.BindGlobal( name, version, WlSeat.BindFactory );
        Seat.Events = new SeatEvents( this );
        _seatName = name;
    }

    internal void EnableInput( )
    {
        _inputEnabled = true;
        UpdateSeatCapabilities( SeatCapabilities );
    }

    private void UpdateSeatCapabilities( WlSeat.CapabilityEnum capabilities )
    {
        SeatCapabilities = capabilities;
        if ( !_inputEnabled )
        {
            SeatChanged?.Invoke( );

            return;
        }

        if ( (capabilities & WlSeat.CapabilityEnum.Pointer) != 0 )
        {
            Pointer ??= Seat!.GetBoundPointer( );
        }
        else if ( Pointer is { } pointer )
        {
            if ( pointer.Version >= 3 )
            {
                pointer.Release( );
            }
            else
            {
                pointer.DestroyProxy( );
            }

            Pointer = null;
        }

        if ( (capabilities & WlSeat.CapabilityEnum.Keyboard) != 0 )
        {
            if ( Keyboard is null )
            {
                Keyboard = Seat!.GetBoundKeyboard( );
                Keyboard.Events = new UnclaimedKeyboard( );
            }
        }
        else if ( Keyboard is { } keyboard )
        {
            if ( keyboard.Version >= 3 )
            {
                keyboard.Release( );
            }
            else
            {
                keyboard.DestroyProxy( );
            }

            Keyboard = null;
        }

        if ( (capabilities & WlSeat.CapabilityEnum.Touch) != 0 )
        {
            Touch ??= Seat!.GetBoundTouch( );
        }
        else if ( Touch is { } touch )
        {
            if ( touch.Version >= 3 )
            {
                touch.Release( );
            }
            else
            {
                touch.DestroyProxy( );
            }

            Touch = null;
        }

        SeatCapabilities = capabilities;
        SeatChanged?.Invoke( );
    }

    private void ReleaseSeat( )
    {
        if ( Seat is null )
        {
            return;
        }

        UpdateSeatCapabilities( 0 );
        try
        {
            if ( Seat.Version >= 5 )
            {
                Seat.Release( );
            }
        }
        catch ( WaylandException error )
        {
            _logger.LogWarning( error, "Wayland proxy cleanup failed." );
        }
        finally
        {
            Seat = null;
            SeatCapabilities = 0;
            _seatName = null;
            SeatChanged?.Invoke( );
        }
    }

    public OutputHost? FindOutput( WlOutput output ) => _outputs.Values.FirstOrDefault( candidate => ReferenceEquals( candidate.Output, output ) );
}
