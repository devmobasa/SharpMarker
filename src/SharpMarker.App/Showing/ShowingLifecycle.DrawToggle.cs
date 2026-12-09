using SharpMarker.Interaction.Presentation;

namespace SharpMarker.App;

/// <summary>The portal drawing key is down, or a released tap is waiting for the keyboard. Only an owning press keeps its start time.</summary>
internal readonly record struct DrawTogglePress( long Session, long? StartedAt, bool TapReleased = false );

internal sealed partial class ShowingLifecycle
{
    private const int DrawToggleHoldMilliseconds = 250;

    private DrawTogglePress? _drawTogglePress;

    private long? DrawToggleKeyboardSince => Current is ShowingState.Open && _heldGeneration is not null ? _controller.State.KeyboardFocusedSince : null;

    public void DrawToggle( bool pressed, long session, long timestamp )
    {
        SettleDrawToggle( );

        if ( !pressed )
        {
            ReleaseDrawToggle( session, timestamp );

            return;
        }

        if ( _drawTogglePress is { TapReleased: false, Session: var active } && active == session )
        {
            return;
        }

        if ( HasDrawingToToggleOff( ) )
        {
            ChangeDrawTogglePress( new( session, null ) );
            StopDrawingForToggle( );

            return;
        }

        ChangeDrawTogglePress( new( session, timestamp ) );
        RequestDrawing( DrawRequest.Held );
    }

    /// <summary>Wakes the owner to drop a hold or tap that never got the keyboard, even if the overlay is still opening.</summary>
    public TimeSpan? NextDelay( )
    {
        if ( _drawTogglePress?.StartedAt is not { } start || DrawToggleKeyboardSince is not null )
        {
            return null;
        }

        var remaining = HoldAcquireLimit - _time.GetElapsedTime( start );

        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    private void SettleDrawToggle( )
    {
        if ( _drawTogglePress is not { StartedAt: { } start } press )
        {
            return;
        }

        var focusedSince = DrawToggleKeyboardSince;
        var waited = _time.GetElapsedTime( start, focusedSince ?? _time.GetTimestamp( ) );
        if ( HasCancelledDrawToggleHold( ) || waited >= HoldAcquireLimit )
        {
            EndHold( );

            return;
        }

        if ( press.TapReleased && focusedSince is not null )
        {
            ChangeDrawTogglePress( null );
            FinishHold( keepDrawing: true );
        }
    }

    // Escape, the chip and keyboard loss can end drawing without a portal release.
    private bool HasCancelledDrawToggleHold( ) => Current is ShowingState.Open && _heldGeneration is { } held &&
                                                  _controller.State.Drawing.Generation != held;

    private bool HasDrawingToToggleOff( )
    {
        if ( Current is ShowingState.Open )
        {
            return _controller.State.Drawing.Requested != DrawRequest.Off;
        }

        return _pending.Drawing is not null;
    }

    private void StopDrawingForToggle( )
    {
        _heldGeneration = null;
        if ( Current is ShowingState.Open )
        {
            ApplyDrawing( DrawRequest.Sticky );

            return;
        }

        _pending = _pending with { Drawing = null };
    }

    private void ReleaseDrawToggle( long session, long timestamp )
    {
        if ( _drawTogglePress is not { TapReleased: false } press || press.Session != session )
        {
            return;
        }

        if ( press.StartedAt is not { } start )
        {
            ChangeDrawTogglePress( null );

            return;
        }

        if ( _time.GetElapsedTime( start, timestamp ) < TimeSpan.FromMilliseconds( DrawToggleHoldMilliseconds ) )
        {
            ChangeDrawTogglePress( press with { TapReleased = true } );
            SettleDrawToggle( );

            return;
        }

        EndHold( );
    }

    public void LoseDrawingShortcuts( long session )
    {
        if ( _drawTogglePress is { } press && press.Session != session )
        {
            return;
        }

        EndHold( );
    }

    // Keep ignoring repeats when a different drawing request replaces this hold.
    private void RetireDrawToggle( )
    {
        if ( _drawTogglePress is { StartedAt: not null } press )
        {
            ChangeDrawTogglePress( press.TapReleased ? null : new( press.Session, null ) );
        }
    }

    private void ChangeDrawTogglePress( DrawTogglePress? press ) => _drawTogglePress = press;
}
