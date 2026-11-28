using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

internal readonly record struct TabletBarrelChange( uint Code, bool Pressed );

/// <summary>Accumulates one tool frame, dispatching barrels before tips and clearing both after every frame.</summary>
internal sealed class TabletFrameBuffer( Func<TabletBarrelChange, bool> barrel, Action<bool> tip )
{
    private const uint MaximumPressure = 65535;

    private readonly List<bool> _tips = [];

    private readonly List<TabletBarrelChange> _barrels = [];

    private PointerButtons _physicalBarrels;

    private PointerButtons _admittedBarrels;

    internal Point2 Local { get; private set; }

    internal float Pressure { get; private set; }

    internal bool HasPosition { get; private set; }

    internal bool Moved { get; set; }

    internal bool PressureChanged { get; private set; }

    /// <summary>Whether the physical tip is currently down, independently of this frame's transitions.</summary>
    internal bool TipDown { get; private set; }

    internal bool HasFreshPress => _tips.Contains( true );

    internal bool HasRelease => _tips.Contains( false );

    internal void Enter( )
    {
        Pressure = 0;
        HasPosition = false;
        TipDown = false;
        _physicalBarrels = PointerButtons.None;
        ForgetBarrelAdmission( );
    }

    internal void Move( Point2 local )
    {
        Moved |= !HasPosition || Local != local;
        Local = local;
        HasPosition = true;
    }

    internal void SetPressure( uint pressure, bool supported )
    {
        var normalized = Math.Min( pressure, MaximumPressure ) / ( float ) MaximumPressure;
        PressureChanged |= supported && normalized != Pressure;
        Pressure = normalized;
    }

    internal void Tip( bool pressed )
    {
        TipDown = pressed;
        _tips.Add( pressed );
    }

    internal void Button( uint code, bool pressed )
    {
        if ( EvdevButtons.TryMapStylus( code, out var mapped ) )
        {
            var flag = EvdevButtons.Flag( mapped );
            _physicalBarrels = pressed ? _physicalBarrels | flag : _physicalBarrels & ~flag;
        }

        _barrels.Add( new( code, pressed ) );
    }

    private void DispatchBarrel( TabletBarrelChange change )
    {
        var admitted = barrel( change );
        if ( EvdevButtons.TryMapStylus( change.Code, out var mapped ) )
        {
            var flag = EvdevButtons.Flag( mapped );
            if ( admitted && change.Pressed )
            {
                _admittedBarrels |= flag;
            }
            else if ( !change.Pressed )
            {
                _admittedBarrels &= ~flag;
            }
        }
    }

    /// <summary>A fresh admitted tip applies only barrels still physically held, never a refused hover transition that already ended.</summary>
    internal void AdmitHeldBarrels( )
    {
        AdmitHeldBarrel( MouseButton.StylusPrimary, EvdevButtons.StylusPrimary );
        AdmitHeldBarrel( MouseButton.StylusSecondary, EvdevButtons.StylusSecondary );
    }

    private void AdmitHeldBarrel( MouseButton button, uint code )
    {
        var flag = EvdevButtons.Flag( button );
        if ( (_physicalBarrels & ~_admittedBarrels & flag) != PointerButtons.None )
        {
            DispatchBarrel( new( code, true ) );
        }
    }

    internal void ForgetBarrelAdmission( ) => _admittedBarrels = PointerButtons.None;

    internal void DispatchCurrent( )
    {
        foreach ( var change in _barrels )
        {
            DispatchBarrel( change );
        }

        foreach ( var pressed in _tips )
        {
            tip( pressed );
        }

        _tips.Clear( );
        _barrels.Clear( );
        Moved = false;
        PressureChanged = false;
    }

    internal void Leave( )
    {
        TipDown = false;
        _physicalBarrels = PointerButtons.None;
        ForgetBarrelAdmission( );
    }
}
