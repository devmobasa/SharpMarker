using global::Wayland;
using global::Wayland.SourceGenerator;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Platform.Wayland;

/// <summary>The physical touch device: admission, placed frames, page edges and immediate endings.</summary>
internal sealed class SeatTouch( SeatInput owner, FingerDrawingMode mode, TimeProvider time, Action<InputEvent> dispatch ) : WlTouch.IEvents
{
    internal TouchSequence Sequence { get; } = new( mode, time );

    private readonly TouchFrameBuffer _frames = new( );

    private (int Width, int Height) _size = owner.TouchSize;

    /// <summary>The finger moved in the touch frame under way, which goes out when that frame ends, whatever the pointer does.</summary>
    private bool _motion;

    private long Now => time.GetTimestamp( );

    /// <summary>
    /// A finger on the overlay acts as the left button wherever it lands: on the canvas it draws, on the chrome it clicks. Where it lands
    /// goes out first as motion, so the surface under it is found as under a pointer. A finger is not taken while a mouse button is held,
    /// so it never runs into a mouse stroke.
    /// Admission checks the palm policy before placement, so quarantined fingers never move the toolbar or send input.
    /// </summary>
    public void OnDown( uint serial, uint time, WlSurface surface, int id, WlFixed x, WlFixed y )
    {
        UpdateCoordinates( );

        var admitted = Sequence.TryDown( id, owner.PenContact, seatAvailable: !owner.HasContact );
        if ( Sequence.QuarantineReason is { } reason )
        {
            Cancel( reason, quarantine: true );

            return;
        }

        if ( !admitted || owner.HasContact && owner.FingerContact is null )
        {
            ReportRejectedPress( );

            return;
        }

        // A finger on another of the overlay's monitors brings the toolbar there, or draws there at once where the toolbar stays.
        // A secondary finger only queries the layout; it must never request toolbar placement.
        var ownsSeat = owner.FingerContact is null;
        var secondary = !ownsSeat;
        var place = owner.PlaceTouch( surface, secondary );
        if ( place is null || !owner.AcceptsTouch )
        {
            ReportRejectedPress( );

            return;
        }

        owner.TouchPressed( );
        if ( ownsSeat )
        {
            owner.StartTouch( id, place.Value );
            _motion = false;
        }

        var position = new Point2( ( float ) ( double ) x, ( float ) ( double ) y ) + place.Value;
        if ( ownsSeat )
        {
            owner.NoteTouchPosition( position );
        }

        Send( _frames.Flush( Now, owner.Mods, boundary: false ) );
        dispatch( _frames.Down( id, surface.Handle.ToInt64( ), place.Value, position, Now, owner.Mods ) );
    }

    internal bool TryAdmitMouseButton( bool entered, uint code, bool pressed, out MouseButton button )
    {
        button = default;
        if ( entered && owner.AcceptsTouch && EvdevButtons.TryMap( code, out button ) )
        {
            return true;
        }

        ReportRejectedPress( pressed );

        return false;
    }

    internal bool TryAdmitPenTip( bool near, bool positioned )
    {
        if ( near && positioned && owner.AcceptsTouch && (!owner.HasContact || owner.FingerContact is not null) )
        {
            return true;
        }

        ReportRejectedPress( );

        return false;
    }

    internal bool TryAdmitStylusButton( bool near, bool positioned, uint code, bool pressed, out MouseButton button )
    {
        button = default;
        if ( near && positioned && owner.AcceptsTouch && EvdevButtons.TryMapStylus( code, out button ) )
        {
            return true;
        }

        ReportRejectedPress( pressed );

        return false;
    }

    /// <summary>Both mouse rejection paths keep their swallowed releases and synchronously interrupt a possible touch tap.</summary>
    internal PointerButtons RejectMouseButton( PointerButtons swallowed, PointerButtons flag, bool pressed )
    {
        ReportRejectedPress( pressed );

        return pressed ? swallowed | flag : swallowed & ~flag;
    }

    private void ReportRejectedPress( bool pressed = true )
    {
        if ( pressed && _frames.HasContacts )
        {
            // Monitor placement is deferred; this press must reach Host before the next physical lift in the same dispatch.
            dispatch( new PointerPressRejected( Now ) );
        }
    }

    /// <summary>
    /// Lifting the finger releases the button where it last was. The pointer then takes over where it rests, or with no pointer over the
    /// overlay nothing hovers.
    /// </summary>
    public void OnUp( uint serial, uint time, int id )
    {
        UpdateCoordinates( );
        Sequence.Up( id );
        if ( !_frames.Contains( id ) )
        {
            return;
        }

        var owns = owner.FingerContact == id;
        if ( owns )
        {
            Flush( boundary: false );
            if ( owner.FingerContact != id )
            {
                // Its stroke ended at another page's edge, and its release went with it.
                // Its physical up must still reach recognition so the spent sequence can drain.
                dispatch( _frames.Up( id, Now, owner.Mods ) );

                return;
            }
        }
        else
        {
            Send( _frames.Flush( Now, owner.Mods, boundary: false ) );
        }

        dispatch( _frames.Up( id, Now, owner.Mods ) );
        if ( owns )
        {
            owner.ReleaseTouch( id );
        }
    }

    public void OnMotion( uint time, int id, WlFixed x, WlFixed y )
    {
        _frames.Motion( id, new( ( float ) ( double ) x, ( float ) ( double ) y ), Now );

        if ( owner.FingerContact == id )
        {
            _motion = true;
        }
    }

    public void OnFrame( ) => Flush( boundary: true );

    /// <summary>The compositor took the touch, as for a gesture of its own: what the finger was doing is abandoned, a stroke included.</summary>
    public void OnCancel( ) => Cancel( TouchCancelReason.Compositor );

    public void OnShape( int id, WlFixed major, WlFixed minor )
    {
    }

    public void OnOrientation( int id, WlFixed orientation )
    {
    }

    internal void CoordinatesChanged( )
    {
        _frames.CoordinatesChanged( );
        _size = owner.TouchSize;
    }

    private void UpdateCoordinates( )
    {
        if ( _size != owner.TouchSize )
        {
            CoordinatesChanged( );
        }
    }

    /// <summary>The finger's motion in the frame that just ended, whatever the pointer did meanwhile.</summary>
    private void Flush( bool boundary )
    {
        UpdateCoordinates( );

        if ( owner.FingerContact is { } id && _motion )
        {
            _motion = false;
            var position = _frames.PositionOf( id );
            if ( owner.TouchEdgeBefore( position ) is { } edge )
            {
                EndAtPageEdge( id, edge, boundary );

                return;
            }

            owner.NoteTouchPosition( position );
        }

        Send( _frames.Flush( Now, owner.Mods, boundary ) );
    }

    /// <summary>A finger that crossed onto a monitor showing another page lifts at the edge, and does nothing more until it is lifted.</summary>
    private void EndAtPageEdge( int id, Point2 edge, bool boundary )
    {
        _frames.MoveToEdge( id, edge, Now );
        owner.NoteTouchPosition( edge );
        Send( _frames.Flush( Now, owner.Mods, boundary ) );
        dispatch( new TouchCanceled( Now, _frames.Sequence, TouchCancelReason.PageEdge, owner.TouchKeepsHover, owner.Mods ) );
        // Keep physical contacts and their sequence identity: releases drain the spent gesture, including after a new finger lands.
        owner.ReleaseTouch( id );
    }

    /// <summary>
    /// A canceled touch ends its capture and abandons its stroke. With no mouse over the overlay nothing points at it any more; a mouse over
    /// it keeps what it shows, as the laser over the toolbar, and takes over where it rests.
    /// A quarantined sequence keeps draining its physical fingers until all lift.
    /// Retargeting to another monitor preserves physical fingers and quarantine while the old surface remains an overlay mirror.
    /// </summary>
    internal void Cancel( TouchCancelReason reason, bool quarantine = false, bool preserve = false )
    {
        if ( preserve )
        {
            reason = TouchCancelReason.SurfaceRetargeted;
        }

        Sequence.End( quarantine, preserve, reason );
        _motion = false;
        var owned = owner.FingerContact is not null;
        if ( owned || _frames.HasContacts )
        {
            dispatch( new TouchCanceled( Now, _frames.Sequence, reason, owner.TouchKeepsHover, owner.Mods ) );
        }

        if ( !preserve )
        {
            _frames.Clear( );
        }

        if ( owned )
        {
            owner.AbandonTouch( );
        }
    }

    private void Send( TouchFrame? frame )
    {
        if ( frame is not null )
        {
            dispatch( frame );
        }
    }
}
