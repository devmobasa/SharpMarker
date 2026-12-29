using global::Wayland;
using Microsoft.Extensions.Logging;

namespace Wayscriber.Platform.Wayland;

internal sealed partial class OverlaySurface
{
    internal const int KeyboardReclaimWindowSeconds = 1;

    private readonly ILogger _logger;

    private long? _lastKeyboardReclaim;

    private bool _keyboardReclaimBlocked;

    private WlCallback? _keyboardReclaimBarrier;

    private OverlayKeyboard _keyboard;

    /// <summary>Passthrough gives up the keyboard and keeps the overlay mapped; layer-shell only, as a toplevel unmaps without focus.</summary>
    internal bool SupportsPassthrough => _shell.SupportsKeyboardClaim;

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

    /// <summary>Apply a desktop's pointer policy after the input batch, with the same barrier as other deliberate claim changes.</summary>
    internal void FollowPointerKeyboard( OverlayKeyboard mode )
    {
        if ( _dialog || _disposed || Closed || !SupportsPassthrough || mode == _keyboard )
        {
            return;
        }

        Keyboard( mode );
        Surface.Commit( );
        AwaitKeyboardTransition( restoreMode: false );
    }

    /// <summary>A fresh press authorizes recovery again; motion, hover, releases and timers never do.</summary>
    internal void ResetKeyboardReclaim( )
    {
        _lastKeyboardReclaim = null;
        _keyboardReclaimBlocked = false;
    }

    internal void NotePress( bool pressed )
    {
        if ( pressed )
        {
            ResetKeyboardReclaim( );
        }
    }

    /// <summary>Only the confirmed seat calls this, for an unexpected loss of its current drawing claim.</summary>
    private void ReclaimDrawingKeyboard( )
    {
        if ( !CanReclaimDrawingKeyboard( ) )
        {
            return;
        }

        var now = _time.GetTimestamp( );
        if ( _lastKeyboardReclaim is { } last && _time.GetElapsedTime( last, now ).TotalSeconds < KeyboardReclaimWindowSeconds )
        {
            _keyboardReclaimBlocked = true;
            _logger.LogDebug( "Drawing keyboard lost again within the reclaim window; waiting for interaction or a claim change." );

            return;
        }

        _lastKeyboardReclaim = now;

        // Layer state is double buffered: both edges need their own commit to make this a new claim.
        _shell.ReleaseKeyboard( );
        Surface.Commit( );
        _shell.ClaimKeyboard( );
        Surface.Commit( );
        // Focus flaps queued with our own transition cannot count as a second external loss.
        AwaitKeyboardTransition( restoreMode: true );
        _logger.LogDebug( "Reasserted the drawing keyboard claim after an unexpected keyboard leave." );
    }

    private bool CanReclaimDrawingKeyboard( ) => _keyboard != OverlayKeyboard.None && !_dialog && !_disposed && !Closed &&
        SupportsPassthrough && !_keyboardReclaimBlocked && _keyboardReclaimBarrier is null;

    private void EndKeyboardHold( )
    {
        ResetKeyboardReclaim( );
        _shell.ShareKeyboard( );
        Surface.Commit( );
        AwaitKeyboardTransition( restoreMode: false );
    }

    private void AwaitKeyboardTransition( bool restoreMode )
    {
        _keyboardReclaimBarrier?.DestroyProxy( );
        _keyboardReclaimBarrier = _connection.Display.Sync( );
        _keyboardReclaimBarrier.Events = new KeyboardReclaimSettled( this, _keyboardReclaimBarrier, restoreMode );
    }

    private sealed class KeyboardReclaimSettled( OverlaySurface owner, WlCallback callback, bool restoreMode = true ) : WlCallback.IEvents
    {
        public void OnDone( uint callbackData )
        {
            callback.DestroyProxy( );
            owner._keyboardReclaimBarrier = null;
            if ( restoreMode && owner.CanRestoreOnDemand( ) )
            {
                owner._shell.ShareKeyboard( );
                owner.Surface.Commit( );
                owner.AwaitKeyboardTransition( restoreMode: false );
            }
        }
    }

    private bool CanRestoreOnDemand( ) => _keyboard == OverlayKeyboard.Normal && Claim.Deadline is null && !_dialog && !_disposed && !Closed;
}
