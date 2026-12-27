using FakeInput;
using global::Wayland;
using global::Wayland.SourceGenerator;
using Microsoft.Extensions.Logging;
using WlrVirtualPointerUnstable;

namespace Wayscriber.Platform.Wayland;

/// <summary>Raw Wayland scroll data accumulated for one <c>wl_pointer.frame</c> without heap allocation.</summary>
internal struct RawAxis
{
    public double Value;

    public int Discrete;

    public int Value120;

    public bool Stop;

    public bool Seen;

    public readonly bool HasAny => Seen || Value != 0 || Discrete != 0 || Value120 != 0 || Stop;
}

/// <summary>One raw wheel frame ready to replay through <see cref="PointerInjector"/>.</summary>
internal struct RawWheelFrame
{
    public uint Time;

    public WlPointer.AxisSourceEnum? Source;

    public RawAxis Vertical;

    public RawAxis Horizontal;

    public readonly bool HasAny => Vertical.HasAny || Horizontal.HasAny;

    public void RecordValue( uint time, WlPointer.AxisEnum axis, double value )
    {
        Time = time;
        if ( axis == WlPointer.AxisEnum.VerticalScroll )
        {
            Vertical.Value += value;
            Vertical.Seen = true;
        }
        else if ( axis == WlPointer.AxisEnum.HorizontalScroll )
        {
            Horizontal.Value += value;
            Horizontal.Seen = true;
        }
    }

    public void RecordDiscrete( WlPointer.AxisEnum axis, int discrete )
    {
        if ( axis == WlPointer.AxisEnum.VerticalScroll )
        {
            Vertical.Discrete += discrete;
            Vertical.Seen = true;
        }
        else if ( axis == WlPointer.AxisEnum.HorizontalScroll )
        {
            Horizontal.Discrete += discrete;
            Horizontal.Seen = true;
        }
    }

    public void RecordValue120( WlPointer.AxisEnum axis, int value120 )
    {
        if ( axis == WlPointer.AxisEnum.VerticalScroll )
        {
            Vertical.Value120 += value120;
            Vertical.Seen = true;
        }
        else if ( axis == WlPointer.AxisEnum.HorizontalScroll )
        {
            Horizontal.Value120 += value120;
            Horizontal.Seen = true;
        }
    }

    public void RecordStop( uint time, WlPointer.AxisEnum axis )
    {
        Time = time;
        if ( axis == WlPointer.AxisEnum.VerticalScroll )
        {
            Vertical.Stop = true;
            Vertical.Seen = true;
        }
        else if ( axis == WlPointer.AxisEnum.HorizontalScroll )
        {
            Horizontal.Stop = true;
            Horizontal.Seen = true;
        }
    }
}

/// <summary>Registry advertisements collected during initialization so wlr virtual pointer is preferred over KWin fake input.</summary>
internal sealed class PointerInjectorCandidates
{
    internal (uint Name, uint Version)? Wlr { get; set; }

    internal (uint Name, uint Version)? KwinFakeInput { get; set; }

    internal bool TryRecord( uint name, string @interface, uint version )
    {
        if ( @interface == Wayscriber.Interaction.Names.WaylandInterfaceNames.ZwlrVirtualPointerManagerV1 )
        {
            Wlr = (name, version);

            return true;
        }

        if ( @interface == Wayscriber.Interaction.Names.WaylandInterfaceNames.OrgKdeKwinFakeInput )
        {
            KwinFakeInput = (name, version);

            return true;
        }

        return false;
    }

    internal void Remove( uint name )
    {
        if ( Wlr?.Name == name )
        {
            Wlr = null;
        }

        if ( KwinFakeInput?.Name == name )
        {
            KwinFakeInput = null;
        }
    }
}

/// <summary>Injects pointer motion and wheel frames through either <c>zwlr_virtual_pointer_manager_v1</c> or KWin's <c>org_kde_kwin_fake_input</c>.</summary>
internal sealed class PointerInjector : IDisposable
{
    private const uint MaxWlrVersion = 2;

    private const uint MaxKwinFakeInputVersion = 1;

    private const uint KwinDestroyVersion = 5;

    private const int Value120PerNotch = 120;

    private const string FakeInputApplication = "wayscriber";

    private const string FakeInputReason = "scroll the window under the overlay";

    private readonly ILogger _logger;

    private ZwlrVirtualPointerManagerV1? _wlrManager;

    private WlSeat? _pointerSeat;

    private ZwlrVirtualPointerV1? _virtualPointer;

    private OrgKdeKwinFakeInput? _kwinFakeInput;

    private bool _disposed;

    private PointerInjector( ZwlrVirtualPointerManagerV1 wlrManager, ILogger logger )
    {
        _wlrManager = wlrManager;
        _logger = logger;
    }

    private PointerInjector( OrgKdeKwinFakeInput kwinFakeInput, ILogger logger )
    {
        _kwinFakeInput = kwinFakeInput;
        _logger = logger;
    }

    /// <summary>Binds the preferred available injector from <paramref name="candidates"/>, or logs one warning and returns null.</summary>
    internal static PointerInjector? Bind( WlRegistry registry, PointerInjectorCandidates candidates, ILogger logger )
    {
        if ( candidates.Wlr is { } wlr )
        {
            try
            {
                var manager = registry.BindGlobal( wlr.Name, Math.Min( wlr.Version, MaxWlrVersion ), ZwlrVirtualPointerManagerV1.BindFactory );

                return new( manager, logger );
            }
            catch ( WaylandException error )
            {
                logger.LogDebug( error, "zwlr_virtual_pointer_manager_v1 bind failed." );
            }
        }

        if ( candidates.KwinFakeInput is { } kwin )
        {
            try
            {
                var version = Math.Min( kwin.Version, MaxKwinFakeInputVersion );
                var fake = registry.BindGlobal( kwin.Name, version, OrgKdeKwinFakeInput.BindFactory );
                fake.Authenticate( FakeInputApplication, FakeInputReason );

                return new( fake, logger );
            }
            catch ( WaylandException error )
            {
                logger.LogDebug( error, "org_kde_kwin_fake_input bind failed." );
            }
        }

        logger.LogWarning(
            "scroll_passthrough is on, but the compositor offers neither zwlr_virtual_pointer_manager_v1 nor org_kde_kwin_fake_input; " +
            "the wheel stays with wayscriber." );

        return null;
    }

    /// <summary>
    /// Converts a frame's notches into <c>axis_discrete</c> steps. The virtual pointer protocol has no <c>value120</c>, so a partial
    /// high-resolution notch goes out as continuous motion only.
    /// </summary>
    internal static int WholeNotches( in RawAxis axis )
    {
        if ( axis.Value120 == 0 )
        {
            return axis.Discrete;
        }

        return axis.Value120 % Value120PerNotch == 0 ? axis.Value120 / Value120PerNotch : 0;
    }

    internal void Motion( WlSeat seat, uint time, double dx )
    {
        if ( _wlrManager is not null )
        {
            var pointer = EnsureWlrPointer( seat );
            pointer.Motion( time, new WlFixed( dx ), new WlFixed( 0 ) );
            pointer.Frame( );

            return;
        }

        _kwinFakeInput?.PointerMotion( new WlFixed( dx ), new WlFixed( 0 ) );
    }

    internal void Scroll( WlSeat seat, uint time, in RawWheelFrame frame )
    {
        if ( _wlrManager is not null )
        {
            var pointer = EnsureWlrPointer( seat );
            var verticalMoved = SendWlrAxisMotion( pointer, time, WlPointer.AxisEnum.VerticalScroll, in frame.Vertical, frame.Source );
            var horizontalMoved = SendWlrAxisMotion( pointer, time, WlPointer.AxisEnum.HorizontalScroll, in frame.Horizontal, frame.Source );
            if ( verticalMoved || horizontalMoved )
            {
                pointer.Frame( );
            }

            // wlroots zeroes an axis's pending delta on axis_stop, so the stop goes out in a frame of its own.
            if ( frame.Vertical.Stop || frame.Horizontal.Stop )
            {
                SendWlrAxisStop( pointer, time, WlPointer.AxisEnum.VerticalScroll, frame.Vertical.Stop, frame.Source );
                SendWlrAxisStop( pointer, time, WlPointer.AxisEnum.HorizontalScroll, frame.Horizontal.Stop, frame.Source );
                pointer.Frame( );
            }

            return;
        }

        if ( _kwinFakeInput is { } fake )
        {
            if ( frame.Vertical.Value != 0 )
            {
                fake.Axis( ( uint ) WlPointer.AxisEnum.VerticalScroll, new WlFixed( frame.Vertical.Value ) );
            }

            if ( frame.Horizontal.Value != 0 )
            {
                fake.Axis( ( uint ) WlPointer.AxisEnum.HorizontalScroll, new WlFixed( frame.Horizontal.Value ) );
            }
        }
    }

    private ZwlrVirtualPointerV1 EnsureWlrPointer( WlSeat seat )
    {
        if ( _virtualPointer is not null && _pointerSeat != seat )
        {
            DestroyVirtualPointer( );
        }

        if ( _virtualPointer is null )
        {
            _pointerSeat = seat;
            _virtualPointer = _wlrManager!.CreateBoundVirtualPointer( seat );
        }

        return _virtualPointer;
    }

    private static bool SendWlrAxisMotion( ZwlrVirtualPointerV1 pointer, uint time, WlPointer.AxisEnum axis, in RawAxis raw,
        WlPointer.AxisSourceEnum? source )
    {
        var notches = WholeNotches( in raw );

        // wlroots adds axis and axis_discrete deltas together, so send only one of them.
        if ( notches != 0 )
        {
            pointer.AxisDiscrete( time, axis, new WlFixed( raw.Value ), notches );
        }
        else if ( raw.Value != 0 )
        {
            pointer.Axis( time, axis, new WlFixed( raw.Value ) );
        }
        else
        {
            return false;
        }

        // Hyprland and older wlroots apply axis_source to the slot of the preceding axis request.
        if ( source is { } axisSource )
        {
            pointer.AxisSource( axisSource );
        }

        return true;
    }

    private static void SendWlrAxisStop( ZwlrVirtualPointerV1 pointer, uint time, WlPointer.AxisEnum axis, bool stop,
        WlPointer.AxisSourceEnum? source )
    {
        if ( !stop )
        {
            return;
        }

        pointer.AxisStop( time, axis );
        if ( source is { } axisSource )
        {
            pointer.AxisSource( axisSource );
        }
    }

    private void DestroyVirtualPointer( )
    {
        var pointer = _virtualPointer;
        _virtualPointer = null;
        _pointerSeat = null;
        if ( pointer is null )
        {
            return;
        }

        try
        {
            pointer.Destroy( );
        }
        catch ( WaylandException error )
        {
            _logger.LogDebug( error, "Failed to destroy zwlr_virtual_pointer_v1." );
        }
    }

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        DestroyVirtualPointer( );
        if ( _wlrManager is { } manager )
        {
            _wlrManager = null;
            try
            {
                manager.Destroy( );
            }
            catch ( WaylandException error )
            {
                _logger.LogDebug( error, "Failed to destroy zwlr_virtual_pointer_manager_v1." );
            }
        }

        if ( _kwinFakeInput is { } fake )
        {
            _kwinFakeInput = null;
            try
            {
                if ( fake.Version >= KwinDestroyVersion )
                {
                    fake.Destroy( );
                }
                else
                {
                    fake.DestroyProxy( );
                }
            }
            catch ( WaylandException error )
            {
                _logger.LogDebug( error, "Failed to destroy org_kde_kwin_fake_input." );
            }
        }
    }
}
