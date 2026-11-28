using System.Linq;
using CursorShape;
using ExtImageCaptureSource;
using ExtImageCopyCapture;
using FractionalScale;
using global::PresentationTime;
using global::Wayland;
using Microsoft.Extensions.Logging;
using PointerGesturesUnstable;
using SharpMarker.Interaction.Names;
using TabletUnstable;
using TextInputUnstable;
using Viewporter;
using WlrLayerShellUnstable;
using WlrScreencopyUnstable;
using XdgActivation;
using XdgOutputUnstable;
using XdgShell;

namespace SharpMarker.Platform.Wayland;

internal sealed partial class WaylandConnection : IDisposable
{
    /// <summary>xdg-output v3 commits its logical geometry with <c>wl_output.done</c>.</summary>
    private const uint RequiredXdgOutputVersion = 3;

    private const int PointerGesturesReleaseVersion = 2;

    /// <summary>
    /// The presentation-time version bound: version 1 must report a zero refresh for a variable refresh rate, where version 2 may report
    /// the fastest rate, and a held render would then wait for refreshes that do not come (see <see cref="RenderDeadline"/>).
    /// </summary>
    private const uint PresentationVersion = 1;

    private readonly ILogger _logger;

    private readonly WlRegistry _registry;

    private readonly Dictionary<uint, OutputHost> _outputs = new( );

    // Optional; owned here. Each xdg_output is destroyed before its wl_output (see
    // OutputHost.Release). Dispose releases every output before this manager. When the
    // manager's global is removed or another manager is bound, the old manager is destroyed at
    // once; the xdg_outputs it created stay valid and are released later with their outputs.
    private ZxdgOutputManagerV1? _xdgOutputManager;

    private uint? _xdgOutputManagerName;

    private bool _disposed;

    private WaylandConnection( WaylandDisplay display, WlRegistry registry, ILogger logger )
    {
        Display = display;
        _registry = registry;
        _logger = logger;
    }

    public WaylandDisplay Display { get; }

    public WlCompositor? Compositor { get; private set; }

    public WlShm? Shm { get; private set; }

    public ZwlrLayerShellV1? LayerShell { get; private set; }

    public XdgWmBase? XdgWmBase { get; private set; }

    public XdgActivationV1? XdgActivation { get; private set; }

    public WlSeat? Seat { get; private set; }

    public WlSeat.CapabilityEnum SeatCapabilities { get; private set; }

    public WlPointer? Pointer { get; private set; }

    public WlKeyboard? Keyboard { get; private set; }

    public WlTouch? Touch { get; private set; }

    public WpCursorShapeManagerV1? CursorShapes { get; private set; }

    internal ZwpPointerGesturesV1? PointerGestures { get; private set; }

    private uint? _pointerGesturesName;

    internal ZwpTabletManagerV2? Tablets { get; private set; }

    private bool _tabletEnabled;

    internal FingerDrawingMode FingerDrawing { get; private set; }

    public ZwpTextInputManagerV3? TextInputs { get; private set; }

    public WpFractionalScaleManagerV1? FractionalScales { get; private set; }

    public WpViewporter? Viewporter { get; private set; }

    /// <summary>Presentation feedback, which says when a commit reached the screen; absent on compositors without it.</summary>
    public WpPresentation? Presentation { get; private set; }

    /// <summary>ext-image-copy-capture, the standard way to read an output's pixels; absent on compositors without it.</summary>
    public ExtImageCopyCaptureManagerV1? CopyCapture { get; private set; }

    /// <summary>Output sources for <see cref="CopyCapture"/>.</summary>
    public ExtOutputImageCaptureSourceManagerV1? OutputCaptureSources { get; private set; }

    /// <summary>wlr-screencopy, the older wlroots protocol, for compositors without ext-image-copy-capture.</summary>
    public ZwlrScreencopyManagerV1? Screencopy { get; private set; }

    /// <summary>The clock presentation timestamps use, from <c>wp_presentation.clock_id</c>; null until the compositor names it.</summary>
    public uint? PresentationClock { get; private set; }

    public event Action? SeatChanged;

    public IEnumerable<OutputHost> Outputs => _outputs.Values;

    internal Dictionary<uint, OutputHost>.ValueCollection OutputValues => _outputs.Values;

    public WaylandCapabilities Capabilities => new( Compositor is not null, Shm is not null, LayerShell is not null, XdgWmBase is not null,
        LayerShell is null ? 0 : ( uint ) LayerShell.Version, XdgWmBase is null ? 0 : ( uint ) XdgWmBase.Version );

    private sealed class RegistryListener : WlRegistry.IEvents
    {
        private readonly WaylandConnection _owner;

        public RegistryListener( WaylandConnection owner )
        {
            _owner = owner;
        }

        public void OnGlobal( uint name, string @interface, uint version )
        {
            try
            {
                switch ( @interface )
                {
                    case WaylandInterfaceNames.WlCompositor:
                        _owner.Compositor = _owner._registry.BindGlobal( name, version, WlCompositor.BindFactory );

                        break;
                    case WaylandInterfaceNames.WlShm:
                        _owner.Shm = _owner._registry.BindGlobal( name, version, WlShm.BindFactory );

                        break;
                    case WaylandInterfaceNames.ZwlrLayerShellV1:
                        _owner.LayerShell = _owner._registry.BindGlobal( name, version, ZwlrLayerShellV1.BindFactory );

                        break;
                    case WaylandInterfaceNames.XdgWmBase:
                        _owner.XdgWmBase = _owner._registry.BindGlobal( name, version, XdgWmBase.BindFactory );
                        _owner.XdgWmBase.Events = new XdgWmBaseEvents( _owner );

                        break;
                    case WaylandInterfaceNames.XdgActivationV1:
                        _owner.XdgActivation = _owner._registry.BindGlobal( name, version, XdgActivationV1.BindFactory );

                        break;
                    case WaylandInterfaceNames.WlOutput:
                        var output = _owner._registry.BindGlobal( name, version, WlOutput.BindFactory );
                        var info = new OutputHost( name, output, _owner._logger );
                        output.Events = new OutputEvents( info );
                        _owner._outputs[name] = info;
                        if ( _owner._xdgOutputManager is { } manager )
                        {
                            info.AttachXdgOutput( manager );
                        }

                        break;
                    case WaylandInterfaceNames.ZxdgOutputManagerV1:
                        _owner.BindXdgOutputManager( name, version );

                        break;
                    case WaylandInterfaceNames.WpCursorShapeManagerV1:
                        _owner.CursorShapes = _owner._registry.BindGlobal( name, version, WpCursorShapeManagerV1.BindFactory );

                        break;
                    case WaylandInterfaceNames.ZwpPointerGesturesV1:
                        _owner.PointerGestures = _owner._registry.BindGlobal( name, version, ZwpPointerGesturesV1.BindFactory );
                        _owner._pointerGesturesName = name;
                        _owner.SeatChanged?.Invoke( );

                        break;
                    case WaylandInterfaceNames.ZwpTextInputManagerV3:
                        _owner.TextInputs = _owner._registry.BindGlobal( name, version, ZwpTextInputManagerV3.BindFactory );

                        break;
                    case WaylandInterfaceNames.WpFractionalScaleManagerV1:
                        _owner.FractionalScales = _owner._registry.BindGlobal( name, version, WpFractionalScaleManagerV1.BindFactory );

                        break;
                    case WaylandInterfaceNames.WpViewporter:
                        _owner.Viewporter = _owner._registry.BindGlobal( name, version, WpViewporter.BindFactory );

                        break;
                    case WaylandInterfaceNames.ExtImageCopyCaptureManagerV1:
                        _owner.CopyCapture = _owner._registry.BindGlobal( name, version, ExtImageCopyCaptureManagerV1.BindFactory );

                        break;
                    case WaylandInterfaceNames.ExtOutputImageCaptureSourceManagerV1:
                        _owner.OutputCaptureSources = _owner._registry.BindGlobal( name, version, ExtOutputImageCaptureSourceManagerV1.BindFactory );

                        break;
                    case WaylandInterfaceNames.ZwlrScreencopyManagerV1:
                        _owner.Screencopy = _owner._registry.BindGlobal( name, version, ZwlrScreencopyManagerV1.BindFactory );

                        break;
                    case WaylandInterfaceNames.WpPresentation:
                        _owner.Presentation = _owner._registry.BindGlobal( name, Math.Min( version, PresentationVersion ), WpPresentation.BindFactory );
                        _owner.Presentation.Events = new PresentationEvents( _owner );

                        break;
                    case WaylandInterfaceNames.ZwpTabletManagerV2 when _owner._tabletEnabled:
                        _owner.Tablets = _owner._registry.BindGlobal( name, version, ZwpTabletManagerV2.BindFactory );
                        _owner.SeatChanged?.Invoke( );

                        break;
                    case WaylandInterfaceNames.WlSeat:
                        _owner.BindSeat( name, version );

                        break;
                    default:
                        break;
                }
            }
            catch ( WaylandException ex )
            {
                _owner._logger.LogWarning( ex, "Failed to bind global {Interface}", @interface );
            }
        }

        public void OnGlobalRemove( uint name )
        {
            if ( _owner._outputs.TryGetValue( name, out var info ) )
            {
                // Release handles the protocol errors a destroyed proxy can raise, and logs them.
                info.NotifyRemoval( );
                info.Release( );
                _owner._outputs.Remove( name );
            }
            else if ( _owner._pointerGesturesName == name )
            {
                _owner.ReleasePointerGestures( );
            }
            else if ( _owner._seatName == name )
            {
                _owner.ReleaseSeat( );
            }
            else if ( _owner._xdgOutputManagerName == name )
            {
                _owner.ReleaseXdgOutputManager( );
            }
        }
    }

    private uint? _seatName;

    private bool _inputEnabled;

    private sealed class SeatEvents : WlSeat.IEvents
    {
        private readonly WaylandConnection _owner;

        public SeatEvents( WaylandConnection owner )
        {
            _owner = owner;
        }

        public void OnCapabilities( WlSeat.CapabilityEnum capabilities )
        {
            _owner.UpdateSeatCapabilities( capabilities );
        }

        public void OnName( string name )
        {
            _owner._logger.LogDebug( "Seat name: {Name}", name );
        }
    }

    private sealed class PresentationEvents( WaylandConnection owner ) : WpPresentation.IEvents
    {
        public void OnClockId( uint clkId ) => owner.PresentationClock = clkId;
    }

    private sealed class XdgWmBaseEvents( WaylandConnection owner ) : XdgWmBase.IEvents
    {
        public void OnPing( uint serial )
        {
            try
            {
                owner.XdgWmBase?.Pong( serial );
            }
            catch ( WaylandException ex )
            {
                owner._logger.LogDebug( ex, "Failed to respond to xdg_wm_base ping." );
            }
        }
    }

    public sealed class OutputHost
    {
        private const int OutputDescriptionVersion = 4;

        private readonly ILogger _logger;

        private ZxdgOutputV1? _xdgOutput;

        private bool _released;

        internal OutputHost( uint globalId, WlOutput output, ILogger logger )
        {
            GlobalId = globalId;
            Output = output;
            _logger = logger;
            Geometry = new OutputGeometryTracker( output.Version );
        }

        public uint GlobalId { get; }

        public WlOutput Output { get; }

        public string? Name { get; internal set; }

        public string? Description { get; internal set; }

        /// <summary>The make and model wl_output reports, which a monitor role can match when connector names change.</summary>
        public string? Make { get; internal set; }

        public string? Model { get; internal set; }

        public int? X { get; internal set; }

        public int? Y { get; internal set; }

        public int? Width { get; internal set; }

        public int? Height { get; internal set; }

        public double? Scale { get; internal set; }

        public int EffectiveScale { get; internal set; } = 1;

        internal event Action? Changed;

        internal event Action? Removed;

        internal void Publish( ) => Changed?.Invoke( );

        internal void NotifyRemoval( )
        {
            IsRemoved = true;
            Removed?.Invoke( );
        }

        /// <summary>The compositor removed this output; a capture of it can no longer be trusted.</summary>
        internal bool IsRemoved { get; private set; }

        internal OutputGeometryTracker Geometry { get; }

        /// <summary>Geometry published by the latest <c>wl_output.done</c>; read on the dispatch thread.</summary>
        internal OutputGeometry? Committed => Geometry.Committed;

        internal bool HasXdgOutput => _xdgOutput is not null;

        internal void AttachXdgOutput( ZxdgOutputManagerV1 manager )
        {
            if ( _xdgOutput is not null || _released )
            {
                return;
            }

            _xdgOutput = manager.GetXdgOutput( Output );
            _xdgOutput.Events = new XdgOutputEvents( Geometry, SetXdgDescription );
        }

        private void SetXdgDescription( string description )
        {
            if ( Output.Version < OutputDescriptionVersion )
            {
                Description = description;
            }
        }

        /// <summary>
        /// Destroys the xdg_output before releasing the wl_output it describes. Idempotent:
        /// a released proxy must never be marshalled again.
        /// </summary>
        internal void Release( )
        {
            if ( _released )
            {
                return;
            }

            _released = true;
            IsRemoved = true;
            var xdgOutput = _xdgOutput;
            _xdgOutput = null;
            try
            {
                xdgOutput?.Destroy( );
            }
            catch ( WaylandException ex )
            {
                // Only a proxy destroyed twice throws; the wl_output is still released below.
                _logger.LogDebug( ex, "Failed to destroy zxdg_output_v1 for output {GlobalId}.", GlobalId );
            }

            try
            {
                if ( Output.Version >= 3 )
                {
                    Output.Release( );
                }
            }
            catch ( WaylandException ex )
            {
                // Only a proxy that is already destroyed throws; nothing is left to release.
                _logger.LogDebug( ex, "Failed to release wl_output {GlobalId}.", GlobalId );
            }
        }
    }

    private sealed class OutputEvents : WlOutput.IEvents
    {
        private readonly OutputHost _info;

        public OutputEvents( OutputHost info )
        {
            _info = info;
        }

        public void OnGeometry( int x, int y, int physicalWidth, int physicalHeight, WlOutput.SubpixelEnum subpixel, string make, string model,
            WlOutput.TransformEnum transform )
        {
            _info.X = x;
            _info.Y = y;
            _info.Make = make;
            _info.Model = model;
            _info.Geometry.SetTransform( transform );
        }

        public void OnMode( WlOutput.ModeEnum flags, int width, int height, int refresh )
        {
            if ( (flags & WlOutput.ModeEnum.Current) != 0 )
            {
                _info.Width = width;
                _info.Height = height;
                _info.Geometry.SetCurrentMode( width, height, refresh );
            }
        }

        public void OnDone( )
        {
            _info.Geometry.Commit( );
            _info.EffectiveScale = ( int ) Math.Max( 1, _info.Scale ?? 1 );
            _info.Publish( );
        }

        public void OnScale( int factor )
        {
            _info.Scale = factor;
        }

        public void OnName( string name )
        {
            _info.Name = name;
            _info.Geometry.SetOutputName( name );
        }

        public void OnDescription( string description )
        {
            _info.Description = description;
        }
    }

    // Version 3: every change is followed by wl_output.done, which commits it.
    private sealed class XdgOutputEvents( OutputGeometryTracker geometry, Action<string> describe ) : ZxdgOutputV1.IEvents
    {
        public void OnLogicalPosition( int x, int y ) => geometry.SetLogicalPosition( x, y );

        public void OnLogicalSize( int width, int height ) => geometry.SetLogicalSize( width, height );

        [Obsolete( "Not sent to version 3 objects; wl_output.done commits instead." )]
        public void OnDone( )
        {
        }

        public void OnName( string name ) => geometry.SetXdgName( name );

        public void OnDescription( string description ) => describe( description );
    }
}
