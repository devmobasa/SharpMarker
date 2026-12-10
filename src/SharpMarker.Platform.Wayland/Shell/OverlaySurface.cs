using System.Collections.Immutable;
using global::Wayland;
using Microsoft.Extensions.Logging;
using SharpMarker.Domain;
using WlrLayerShellUnstable;

namespace SharpMarker.Platform.Wayland;

/// <summary>Owns one shell role and its configure/remap state. All calls belong to the display owner thread.</summary>
internal sealed partial class OverlaySurface : IDisposable, IWaylandShellEvents, WlSurface.IEvents
{
    private readonly WaylandConnection _connection;

    private readonly IWaylandShellAdapter _shell;

    private readonly XdgFocusGate _focus;

    private readonly TimeProvider _time;

    private readonly long _activationDeadline;

    private readonly HashSet<WlOutput> _enteredOutputs = [];

    internal bool NeedsAttachment => _configure is not null;

    internal bool HiddenForDialog => _dialog;

    internal event Action? Abandoned;

    private uint? _configure;

    private bool _dialog;

    // Half a second allows normal dispatch while reducing the dominant wait in COSMIC's measured 1.0–2.2-second dialog return.
    private const double RemapConfigureWaitSeconds = 0.5;

    private RemapConfigure _remapConfigure = new RemapConfigure.Idle( );

    internal bool NeedsRemapReplacement => _remapConfigure is RemapConfigure.Waiting wait && _time.GetTimestamp( ) >= wait.Deadline;

    internal TimeSpan? RemapDelay => _remapConfigure is RemapConfigure.Waiting wait ? DelayUntil( wait.Deadline ) : null;

    private TimeSpan DelayUntil( long deadline ) =>
        TimeSpan.FromSeconds( Math.Max( 0, deadline - _time.GetTimestamp( ) ) / ( double ) _time.TimestampFrequency );

    private void ChangeRemapConfigure( RemapConfigureEvent change ) => _remapConfigure = RemapConfigure.After( _remapConfigure, change );

    private bool _disposed;

    private WaylandConnection.OutputHost? _output;

    internal OverlaySurface( WaylandConnection connection, WaylandConnection.OutputHost? output, IWaylandShellAdapter shell, ILogger logger,
        TimeProvider? time = null, (int Width, int Height)? initialSize = null, bool passive = false )
    {
        Size = initialSize ?? Size;
        _time = time ?? TimeProvider.System;
        _logger = logger;
        _activationDeadline = _time.GetTimestamp( ) + 2 * _time.TimestampFrequency;
        Claim = new( _time );
        _connection = connection;
        _shell = shell;
        _focus = new( shell.RequiresFocusConfirmation );
        Surface = connection.Compositor!.CreateBoundSurface( );
        Surface.Events = this;
        WatchOutput( output );
        if ( !shell.TryAssignRole( connection, output, Surface, this ) )
        {
            Dispose( );

            throw new InvalidOperationException( "The selected shell could not assign an overlay role." );
        }

        if ( passive )
        {
            Keyboard( OverlayKeyboard.None );
            InputArea = default( Rect2 );
        }

        ApplyRegions( false );
        Surface.Commit( );
    }

    internal WlSurface Surface { get; }

    internal (int Width, int Height) Size { get; private set; } = (1920, 1080);

    internal int Scale { get; private set; } = 1;

    internal OutputGeometry? CaptureOutput => _output?.Committed;

    /// <summary>The output the overlay is on, for in-process capture.</summary>
    internal WaylandConnection.OutputHost? CaptureHost => _output;

    internal double RefreshHz => (_output?.Committed?.RefreshMilliHz ?? 60_000) / 1000d;

    internal bool Configured { get; private set; }

    /// <summary>
    /// A frame can be attached: the compositor configured the surface, and no dialog holds it unmapped. A closed surface is each presenter's
    /// own concern: another monitor's waits for its departure, and the toolbar's ends the showing or moves the toolbar in the same step.
    /// </summary>
    internal bool CanPresent => Configured && !_dialog;

    /// <summary>Why the surface can no longer be presented, or null while it can.</summary>
    internal OverlayExitReason? CloseReason { get; private set; }

    internal bool Closed => CloseReason is not null;

    internal bool AcceptsInput => !_dialog && _focus.AcceptsInput && !Closed;

    internal DialogKeyboardClaim Claim { get; }

    internal FrameRequestCoalescer Frames { get; private set; } = new( true );

    internal void ConfigurePacing( bool callbacks ) => Frames = new( callbacks );

    internal event Action? Changed;

    /// <summary>
    /// The compositor sizes the surface; the next attachment acknowledges the serial. A configure that arrives while a dialog holds the
    /// surface unmapped is for the mapping that ended, so it is not taken: the remap asks for its own.
    /// </summary>
    public void OnConfigured( uint serial, uint width, uint height )
    {
        if ( _dialog || Closed || _disposed )
        {
            return;
        }

        Size = (width == 0 ? Size.Width : checked(( int ) width), height == 0 ? Size.Height : checked(( int ) height));
        _configure = serial;
        Configured = true;
        ChangeRemapConfigure( new RemapConfigureEvent.Ended( ) );
        Changed?.Invoke( );
    }

    public void OnClosed( ) => Close( OverlayExitReason.ClosedByCompositor );

    private void OnOutputRemoved( ) => Close( OverlayExitReason.OutputRemoved );

    internal void Close( OverlayExitReason reason )
    {
        ChangeRemapConfigure( new RemapConfigureEvent.Ended( ) );
        CloseReason ??= reason;
        Changed?.Invoke( );
    }

    /// <summary>The part of the surface that takes pointer input while it accepts input, in surface coordinates; all of it when null.</summary>
    internal Rect2? InputArea { get; set; }

    /// <summary>Passthrough gives up the keyboard and keeps the overlay mapped; layer-shell only, as a toplevel unmaps without focus.</summary>
    internal bool SupportsPassthrough => _shell.SupportsKeyboardClaim;

    private OverlayKeyboard _keyboard;

    /// <summary>
    /// How the overlay asks for the keyboard; the next commit applies it. Normal asks for it exclusively until the overlay has it and has been
    /// used, as after a dialog, and on demand after that. Passthrough gives it to the desktop, unless its drawing owns input or waits for the
    /// keyboard, which keeps it exclusively for as long as that lasts.
    /// </summary>
    internal void Keyboard( OverlayKeyboard mode )
    {
        if ( mode == _keyboard || !SupportsPassthrough )
        {
            return;
        }

        _keyboard = mode;
        ResetKeyboardReclaim( );
        Claim.Forget( );
        if ( mode == OverlayKeyboard.None )
        {
            _shell.ReleaseKeyboard( );

            return;
        }

        if ( mode == OverlayKeyboard.OnDemand )
        {
            _shell.ShareKeyboard( );

            return;
        }

        _shell.ClaimKeyboard( );
        if ( mode == OverlayKeyboard.Normal )
        {
            Claim.Hold( _time.GetTimestamp( ) );
        }
    }

    /// <summary>
    /// The input and opaque regions last sent. They are surface state the compositor keeps from commit to commit, so a commit that would send
    /// the same ones sends nothing; remapping after a dialog forgets them, so they are sent again with the new role state.
    /// </summary>
    private (bool Input, Rect2? Area, bool Opaque, (int Width, int Height) Size)? _regions;

    /// <summary>Sends the input and opaque regions the next commit applies, when they differ from those last sent.</summary>
    internal void ApplyRegions( bool opaque )
    {
        var input = AcceptsInput;
        var covered = opaque && !_dialog && _focus.AcceptsInput;
        var regions = (input, input ? InputArea : null, covered, covered ? Size : default);
        if ( _regions == regions )
        {
            return;
        }

        _regions = regions;
        SendInputRegion( input );
        if ( covered )
        {
            using var whole = new RegionOwner( _connection.Compositor!.CreateRegion( ) );
            whole.Region.Add( 0, 0, Size.Width, Size.Height );
            Surface.SetOpaqueRegion( whole.Region );
        }
        else
        {
            Surface.SetOpaqueRegion( null );
        }
    }

    /// <summary>All of the surface takes input, or only the input area, or, while it accepts none, nothing does.</summary>
    private void SendInputRegion( bool input )
    {
        if ( input && InputArea is null )
        {
            Surface.SetInputRegion( null );

            return;
        }

        using var region = new RegionOwner( _connection.Compositor!.CreateRegion( ) );
        if ( input && InputArea is { } area )
        {
            var left = ( int ) MathF.Floor( area.Left );
            var top = ( int ) MathF.Floor( area.Top );
            region.Region.Add( left, top, ( int ) MathF.Ceiling( area.Right ) - left, ( int ) MathF.Ceiling( area.Bottom ) - top );
        }

        Surface.SetInputRegion( region.Region );
    }

    /// <param name="regions">The frame's damage in buffer pixels, reported in whole pixels from each region's top left.</param>
    internal void Attach( WlBuffer buffer, ImmutableArray<Rect2> regions, float? rasterScale = null )
    {
        if ( _configure is { } serial )
        {
            _shell.AcknowledgeConfigure( serial, Size.Width, Size.Height );
            _configure = null;
        }

        Surface.Attach( buffer, 0, 0 );
        foreach ( var region in regions )
        {
            var rect = WholePixels( region );
            if ( Surface.Version >= 4 )
            {
                Surface.DamageBuffer( rect.X, rect.Y, rect.Width, rect.Height );
            }
            else
            {
                var scale = rasterScale ?? Scale;
                var left = ( int ) MathF.Floor( rect.X / scale );
                var top = ( int ) MathF.Floor( rect.Y / scale );
                Surface.Damage( left, top, ( int ) MathF.Ceiling( (rect.X + rect.Width) / scale ) - left,
                    ( int ) MathF.Ceiling( (rect.Y + rect.Height) / scale ) - top );
            }
        }
    }

    /// <summary>A damaged region in whole buffer pixels, as a commit reports it.</summary>
    private static (int X, int Y, int Width, int Height) WholePixels( Rect2 region ) =>
        (( int ) region.Left, ( int ) region.Top, ( int ) MathF.Ceiling( region.Width ), ( int ) MathF.Ceiling( region.Height ));

    internal void UnmapForDialog( )
    {
        ChangeRemapConfigure( new RemapConfigureEvent.Ended( ) );
        _dialog = true;
        ResetKeyboardReclaim( );
        _regions = null;
        Claim.Forget( );
        Frames.Abandon( );
        Abandoned?.Invoke( );
        _shell.ReleaseKeyboard( );
        ApplyRegions( false );
        Surface.Commit( ); // Release keyboard ownership before unmapping the role.
        Surface.Attach( null, 0, 0 );
        Surface.Commit( );
        Configured = false;
        _configure = null;
    }

    internal void RemapAfterDialog( )
    {
        if ( !_dialog || Closed || _disposed )
        {
            return;
        }

        _dialog = false;
        _regions = null;
        _shell.PrepareRemap( );

        // Remapping sends the role state again, which asks for the keyboard; passthrough still holding gives it up again instead, and its
        // drawing keeps it exclusively.
        if ( _keyboard == OverlayKeyboard.None )
        {
            _shell.ReleaseKeyboard( );
        }
        else if ( _keyboard == OverlayKeyboard.Exclusive )
        {
            _shell.ClaimKeyboard( );
        }
        else if ( _keyboard == OverlayKeyboard.OnDemand )
        {
            _shell.ShareKeyboard( );
        }
        else if ( _shell.SupportsKeyboardClaim )
        {
            Claim.Hold( _time.GetTimestamp( ) );
        }

        Surface.Commit( ); // The initial remap is always bufferless; wait for its new configure.
        var deadline = _time.GetTimestamp( ) + ( long ) (_time.TimestampFrequency * RemapConfigureWaitSeconds);
        ChangeRemapConfigure( new RemapConfigureEvent.Remapped( deadline ) );
        Changed?.Invoke( );
    }

    internal void KeyboardFocus( bool gained, bool reclaimAllowed = false )
    {
        if ( _dialog )
        {
            return;
        }

        if ( gained )
        {
            Claim.OnKeyboardEnter( _time.GetTimestamp( ) );
            Transition( _focus.OnKeyboardEnter( ) );
        }
        else
        {
            if ( reclaimAllowed )
            {
                ReclaimDrawingKeyboard( );
            }

            Transition( _focus.OnKeyboardLeave( ), OverlayExitReason.HiddenAfterFocusLoss );
        }
    }

    internal void Input( )
    {
        if ( Claim.OnInput( ) == DialogKeyboardTransition.ShareKeyboard )
        {
            EndKeyboardHold( );
        }
    }

    internal TimeSpan? NextDelay( )
    {
        var deadline = Claim.Deadline;
        if ( _focus.IsAwaitingActivation && !_dialog && _time.GetTimestamp( ) < _activationDeadline )
        {
            deadline = Math.Min( deadline ?? long.MaxValue, _activationDeadline );
        }

        return deadline is { } due ? DelayUntil( due ) : null;
    }

    internal void Tick( )
    {
        var now = _time.GetTimestamp( );
        if ( Claim.OnTick( now ) == DialogKeyboardTransition.ShareKeyboard )
        {
            EndKeyboardHold( );
        }

        if ( now >= _activationDeadline )
        {
            Transition( _focus.OnDeadline( ), OverlayExitReason.ActivationNotObserved );
        }
    }

    private void Transition( XdgFocusTransition transition, OverlayExitReason? terminalReason = null )
    {
        if ( transition == XdgFocusTransition.None )
        {
            return;
        }

        ApplyRegions( false );
        if ( transition == XdgFocusTransition.SuppressAndUnmap )
        {
            ChangeRemapConfigure( new RemapConfigureEvent.Ended( ) );
            Surface.Attach( null, 0, 0 );
            Frames.Abandon( );
            Abandoned?.Invoke( );
            CloseReason ??= terminalReason ?? throw new InvalidOperationException( "A terminal focus transition needs a reason." );
        }

        Surface.Commit( );
        Changed?.Invoke( );
    }

    private void WatchOutput( WaylandConnection.OutputHost? output )
    {
        if ( _output is not null )
        {
            _output.Changed -= OutputChanged;
            _output.Removed -= OnOutputRemoved;
        }

        _output = output;
        if ( output is not null )
        {
            output.Changed += OutputChanged;
            output.Removed += OnOutputRemoved;
            OutputChanged( );
        }
    }

    private void OutputChanged( )
    {
        var scale = _output?.EffectiveScale ?? Scale;
        if ( scale != Scale )
        {
            Scale = scale;
            Changed?.Invoke( );
        }
    }

    public void OnEnter( WlOutput output )
    {
        _enteredOutputs.Add( output );
        WatchOutput( _connection.FindOutput( output ) );
        Transition( _focus.OnOutputEnter( ) );
        Changed?.Invoke( );
    }

    public void OnLeave( WlOutput output )
    {
        _enteredOutputs.Remove( output );
        if ( !_dialog && _enteredOutputs.Count == 0 )
        {
            Transition( _focus.OnOutputReassignmentStarted( ) );
        }

        // While a dialog holds the overlay unmapped, a compositor may report it leaving its output; it is still that output's overlay, and
        // its acquisition still reads that output. A removed output ends the capture instead.
        else if ( !_dialog && _output?.Output == output )
        {
            WatchOutput( _enteredOutputs
                .Select( _connection.FindOutput )
                .FirstOrDefault( ) );
        }
    }

    public void OnPreferredBufferScale( int factor )
    {
        Scale = Math.Max( 1, factor );
        Changed?.Invoke( );
    }

    public void OnPreferredBufferTransform( WlOutput.TransformEnum transform )
    {
    }

    public void Dispose( )
    {
        if ( _disposed )
        {
            return;
        }

        _disposed = true;
        ChangeRemapConfigure( new RemapConfigureEvent.Ended( ) );
        _keyboardReclaimBarrier?.DestroyProxy( );
        _keyboardReclaimBarrier = null;
        WatchOutput( null );
        Frames.Abandon( );
        Abandoned?.Invoke( );
        Claim.Forget( );
        _shell.Dispose( );
        Surface.Destroy( );
    }

    private sealed class RegionOwner( WlRegion region ) : IDisposable
    {
        internal WlRegion Region => region;

        public void Dispose( ) => Region.Destroy( );
    }
}
