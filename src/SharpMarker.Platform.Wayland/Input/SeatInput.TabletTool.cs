using global::Wayland;
using global::Wayland.SourceGenerator;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using TabletUnstable;

namespace SharpMarker.Platform.Wayland;

internal sealed partial class SeatInput
{
    /// <summary>Accumulates one protocol frame before routing it, so coordinates, pressure and shortcut state agree at landing.</summary>
    internal sealed class TabletTool : IDisposable, ZwpTabletToolV2.IEvents
    {
        private readonly ZwpTabletToolV2 _proxy;

        private readonly TabletCursor _cursor;

        private readonly Action<IDisposable> _forget;

        private readonly SeatInput _owner;

        private readonly TabletFrameBuffer _frames;

        private bool _disposed;

        private bool _done;

        private bool _hasPressure;

        private bool _enterPending;

        private bool _leavePending;

        private bool _surfaceMatches;

        /// <summary>Where the surface the pen is near sits relative to the toolbar's: zero on the toolbar's own monitor.</summary>
        private Vector2 _place;

        /// <summary>The overlay's surface the pen is near, and where it is on that surface before its place is added.</summary>
        private WlSurface? _proximity;

        internal bool IsOverOverlay => _proximity is { } surface && _owner.PlaceOf( surface ) is not null;

        internal TabletTool( ZwpTabletToolV2 proxy, Action<IDisposable> forget, SeatInput owner )
        {
            _proxy = proxy;
            _forget = forget;
            _owner = owner;
            _frames = new( button => _owner.TabletBarrel( this, button.Code, button.Pressed ), pressed => _owner.TabletTip( this, pressed ) );
            Identity = proxy.Handle.ToInt64( );
            proxy.Events = this;
            _cursor = new( proxy, owner._connection.CursorShapes );
        }

        internal long Identity { get; }

        internal bool Near { get; set; }

        internal bool IsEraser { get; private set; }

        internal bool HasPosition => _frames.HasPosition;

        internal Point2 Position { get; private set; }

        internal long HoverSequence { get; set; }

        internal float? Pressure => _hasPressure ? _frames.Pressure : null;

        internal bool Hovers( WlSurface surface ) => !_disposed && !_frames.TipDown && _proximity == surface;

        public void OnType( ZwpTabletToolV2.TypeEnum toolType )
        {
            if ( !_done )
            {
                IsEraser = toolType == ZwpTabletToolV2.TypeEnum.Eraser;
            }
        }

        /// <summary>Capabilities before done distinguish a supported zero-pressure reading from a tool with no pressure axis.</summary>
        public void OnCapability( ZwpTabletToolV2.CapabilityEnum capability )
        {
            if ( !_done && capability == ZwpTabletToolV2.CapabilityEnum.Pressure )
            {
                _hasPressure = true;
            }
        }

        public void OnDone( ) => _done = true;

        /// <summary>The proximity serial authorizes cursor changes until this tool leaves; no stale position survives re-entry.</summary>
        public void OnProximityIn( uint serial, ZwpTabletV2 tablet, WlSurface surface )
        {
            _cursor.Enter( serial );

            // A pen near another of the overlay's monitors brings the toolbar there, or draws there at once where the toolbar stays.
            _proximity = surface;
            _owner.Fingers.Sequence.UpdatePenProximity( Identity, _owner.PlaceOf( surface ) is not null );
            Place( _owner.PlaceContact( surface, pressed: false ) );

            _enterPending = true;
            _frames.Enter( );
        }

        public void OnProximityOut( )
        {
            _owner.Fingers.Sequence.UpdatePenProximity( Identity, near: false );
            _leavePending = true;
            _proximity = null;
        }

        /// <summary>The pen is on the toolbar's surface, or at another surface's place where it may draw, or nowhere the overlay takes it.</summary>
        private void Place( Vector2? place )
        {
            _surfaceMatches = place is not null;
            _place = place ?? default;
        }

        /// <summary>
        /// The tip goes down near another of the overlay's monitors, where the pen was refused, also in the frame it came near in: it asks
        /// again, and draws there at once where the toolbar stays and it may, or brings the toolbar, as a finger does.
        /// Only a press from the current frame retries; the toolbar moves and placement is queried again within that same dispatch.
        /// </summary>
        private bool IsTouchingAgainElsewhere( WlSurface surface ) => !_surfaceMatches &&
                                                                   HasPosition &&
                                                                   _frames.HasFreshPress &&
                                                                   _owner._surface.AcceptsInput &&
                                                                   _owner._contact is not (SeatContact.Mouse or SeatContact.Pen) &&
                                                                   _owner.PlaceOf( surface ) is not null;

        /// <summary>Takes the place found for the pen, and enters there at its next frame when it may draw there.</summary>
        private void EnterWhereAdmitted( Vector2? place )
        {
            Place( place );
            if ( !_surfaceMatches )
            {
                return;
            }

            Position = _frames.Local + _place;
            _frames.Moved = HasPosition;
            _enterPending = true;
        }

        /// <summary>
        /// The toolbar moved to another of the overlay's surfaces: the pen leaves, abandoning a stroke under way as a finger's is, and is
        /// placed again relative to the new surface without asking for the toolbar, then enters there at its next frame as on coming near.
        /// </summary>
        internal void PlaceAgain( )
        {
            if ( _disposed || _proximity is not { } surface )
            {
                return;
            }

            if ( Near || _owner.IsPen( this ) )
            {
                _owner.TabletLeft( this );
            }

            EnterWhereAdmitted( _owner.AdmittedPlace( surface ) );
        }

        public void OnDown( uint serial ) => _frames.Tip( true );

        public void OnUp( ) => _frames.Tip( false );

        public void OnMotion( WlFixed x, WlFixed y )
        {
            _frames.Move( new( ( float ) ( double ) x, ( float ) ( double ) y ) );
            Position = _frames.Local + _place;
        }

        /// <summary>Retain the frame's latest pressure even without motion; the contact owner receives that stationary sample.</summary>
        public void OnPressure( uint pressure ) => _frames.SetPressure( pressure, _hasPressure );

        public void OnButton( uint serial, uint button, ZwpTabletToolV2.ButtonStateEnum state ) =>
            _frames.Button( button, state == ZwpTabletToolV2.ButtonStateEnum.Pressed );

        internal void AdmitHeldBarrels( ) => _frames.AdmitHeldBarrels( );

        internal void ForgetBarrelAdmission( ) => _frames.ForgetBarrelAdmission( );

        public void OnFrame( uint time ) => DispatchFrame( );

        private void DispatchFrame( )
        {
            if ( _disposed )
            {
                return;
            }

            // A pen refused near another monitor may draw there once its tip goes down where it can, or bring the toolbar there, as a finger does.
            if ( _proximity is { } surface && IsTouchingAgainElsewhere( surface ) )
            {
                _owner.CancelTouch( quarantine: true, reason: TouchCancelReason.PenTakeover );
                var place = _owner.PlaceContact( surface, pressed: true );
                place ??= _owner._placePenPress?.Invoke( surface );
                EnterWhereAdmitted( place );
            }

            if ( _enterPending )
            {
                _enterPending = false;
                Near = _surfaceMatches && _owner._surface.AcceptsInput;
                if ( Near )
                {
                    RefreshCursor( );
                    _owner.TabletEntered( this );
                }
            }

            _owner.TabletSample( this, _frames.Moved, _frames.PressureChanged );
            // Reconcile holds before admitting a new contact. An existing contact still defers tool changes until its tip-up.
            _frames.DispatchCurrent( );

            if ( _leavePending )
            {
                _leavePending = false;
                _frames.Leave( );
                _owner.TabletLeft( this );
            }
        }

        /// <summary>Restore the near tool immediately after capture, even when no motion or protocol frame follows.</summary>
        internal void RefreshCursor( )
        {
            if ( _disposed || !Near )
            {
                return;
            }

            _cursor.Refresh( _owner.Mouse.Cursor.Hidden, _owner.Mouse.Cursor.Name );
        }

        public void OnRemoved( ) => Dispose( );

        /// <summary>Removal can replace a missing proximity-out; retire input before destroying cursor and protocol resources.</summary>
        public void Dispose( )
        {
            if ( _disposed )
            {
                return;
            }

            _disposed = true;
            _owner.Fingers.Sequence.UpdatePenProximity( Identity, near: false );
            if ( _frames.HasRelease )
            {
                _owner.TabletTip( this, false );
            }

            _owner.TabletLeft( this );
            _cursor.Dispose( );
            _proxy.Destroy( );
            _forget( this );
        }

        public void OnHardwareSerial( uint hardwareSerialHi, uint hardwareSerialLo )
        {
        }

        public void OnHardwareIdWacom( uint hardwareIdHi, uint hardwareIdLo )
        {
        }

        public void OnDistance( uint distance )
        {
        }

        public void OnTilt( WlFixed tiltX, WlFixed tiltY )
        {
        }

        public void OnRotation( WlFixed degrees )
        {
        }

        public void OnSlider( int position )
        {
        }

        public void OnWheel( WlFixed degrees, int clicks )
        {
        }
    }
}
