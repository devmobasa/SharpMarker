using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>Physical fingers, independent of the one contact allowed to draw, and the palm admission policy.</summary>
internal sealed class TouchSequence( FingerDrawingMode mode, TimeProvider time )
{
    internal const int MaximumFingers = 5;

    private const int PenQuietMs = 1000;

    private readonly int[] _ids = new int[MaximumFingers];

    private int _count;

    // Once identities overflow, only an explicit sequence reset can safely admit fingers again.
    private bool _overflowed;

    /// <summary>Physical proximity on any overlay monitor, even one not admitted for drawing or hover.</summary>
    private readonly HashSet<long> _nearPens = [];

    private long? _penLeft;

    internal TouchCancelReason? QuarantineReason { get; private set; }

    internal bool Quarantined => QuarantineReason is not null;

    internal void UpdatePenProximity( long identity, bool near )
    {
        if ( near )
        {
            _nearPens.Add( identity );
        }
        else if ( _nearPens.Remove( identity ) )
        {
            _penLeft = time.GetTimestamp( );
        }
    }

    /// <summary>Recheck palm admission whenever this finger could own the seat, including while ignored fingers remain.</summary>
    internal bool TryDown( int id, bool penTouching, bool seatAvailable )
    {
        if ( _overflowed || Array.IndexOf( _ids, id, 0, _count ) >= 0 )
        {
            return false;
        }

        QuarantineForContact( penTouching, seatAvailable );

        if ( _count == MaximumFingers )
        {
            _overflowed = true;
            QuarantineReason = TouchCancelReason.Overflow;
        }
        else
        {
            _ids[_count++] = id;
        }

        return !Quarantined;
    }

    private void QuarantineForContact( bool penTouching, bool seatAvailable )
    {
        if ( penTouching )
        {
            QuarantineReason ??= TouchCancelReason.PenTakeover;
        }
        else if ( seatAvailable && IsPalm( ) )
        {
            QuarantineReason ??= TouchCancelReason.PalmRejected;
        }
    }

    private bool HasFingers => _count > 0 || _overflowed;

    private bool IsPalm( )
    {
        if ( mode == FingerDrawingMode.Always )
        {
            return false;
        }

        // With native tablet input off no manager is bound: nothing reports proximity or a departure, so fingers act as Always.
        return _nearPens.Count > 0 || _penLeft is { } left && time.GetElapsedTime( left ).TotalMilliseconds < PenQuietMs;
    }

    internal void Up( int id )
    {
        if ( _overflowed )
        {
            return;
        }

        var index = Array.IndexOf( _ids, id, 0, _count );
        if ( index >= 0 )
        {
            _ids[index] = _ids[--_count];
        }

        if ( !HasFingers )
        {
            QuarantineReason = null;
        }
    }

    /// <summary>A monitor retarget keeps physical fingers; a real cancel or surface retirement resets them.</summary>
    internal void End( bool quarantine, bool preserve = false, TouchCancelReason reason = TouchCancelReason.PenTakeover )
    {
        if ( preserve )
        {
            return;
        }

        if ( quarantine && HasFingers )
        {
            QuarantineReason ??= reason;
        }
        else
        {
            QuarantineReason = null;
        }

        if ( !quarantine )
        {
            _count = 0;
            _overflowed = false;
        }
    }
}
