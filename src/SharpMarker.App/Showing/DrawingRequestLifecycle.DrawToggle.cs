using SharpMarker.Interaction.Presentation;

namespace SharpMarker.App;

/// <summary>Timestamp is the start of the hold or of the current repeat suppression interval.</summary>
internal readonly record struct DrawTogglePress( long Session, long Timestamp, bool OwnsHold = true, bool TapReleased = false );

internal sealed partial class DrawingRequestLifecycle
{
    private const int DrawToggleHoldMilliseconds = 250;

    private static readonly TimeSpan DrawToggleRepeatSuppression = TimeSpan.FromSeconds( 1 );

    private DrawTogglePress? _drawTogglePress;

    private long? DrawToggleKeyboardSince =>
        _showing.Current is ShowingState.Open && _heldGeneration is not null ? _controller.State.KeyboardFocusedSince : null;

    internal void DrawToggle( bool pressed, long session, long timestamp )
    {
        SettleDrawToggle( );

        if ( !pressed )
        {
            ReleaseDrawToggle( session, timestamp );

            return;
        }

        if ( _drawTogglePress is { TapReleased: false } active && active.Session == session )
        {
            if ( !active.OwnsHold )
            {
                ChangeDrawTogglePress( active with { Timestamp = timestamp } );
            }

            return;
        }

        if ( HasDrawingToToggleOff( ) )
        {
            ChangeDrawTogglePress( new( session, timestamp, OwnsHold: false ) );
            StopDrawingForToggle( );

            return;
        }

        ChangeDrawTogglePress( new( session, timestamp ) );
        RequestDrawing( DrawRequest.Held );
    }

    /// <summary>Wakes the owner for hold acquisition or repeat suppression expiry, even if the overlay is still opening.</summary>
    internal TimeSpan? NextDelay( )
    {
        if ( _drawTogglePress is not { } press || press.OwnsHold && DrawToggleKeyboardSince is not null )
        {
            return null;
        }

        var limit = press.OwnsHold ? HoldAcquireLimit : DrawToggleRepeatSuppression;
        var remaining = limit - _time.GetElapsedTime( press.Timestamp );

        return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
    }

    internal void SettleDrawToggle( )
    {
        if ( _drawTogglePress is not { } press )
        {
            return;
        }

        if ( !press.OwnsHold )
        {
            if ( _time.GetElapsedTime( press.Timestamp ) >= DrawToggleRepeatSuppression )
            {
                ChangeDrawTogglePress( null );
            }

            return;
        }

        var focusedSince = DrawToggleKeyboardSince;
        var waited = _time.GetElapsedTime( press.Timestamp, focusedSince ?? _time.GetTimestamp( ) );
        if ( HasCancelledDrawToggleHold( ) || waited >= HoldAcquireLimit )
        {
            RetireDrawToggle( );
            FinishHold( keepDrawing: false );

            return;
        }

        if ( press.TapReleased && focusedSince is not null )
        {
            ChangeDrawTogglePress( null );
            FinishHold( keepDrawing: true );
        }
    }

    // Escape, the chip and keyboard loss can end drawing without a portal release.
    private bool HasCancelledDrawToggleHold( ) => _showing.Current is ShowingState.Open && _heldGeneration is { } held &&
                                                  _controller.State.Drawing.Generation != held;

    private bool HasDrawingToToggleOff( )
    {
        if ( _showing.Current is ShowingState.Open )
        {
            return _controller.State.Drawing.Requested != DrawRequest.Off;
        }

        return Pending.Drawing is not null;
    }

    private void StopDrawingForToggle( )
    {
        _heldGeneration = null;
        if ( _showing.Current is ShowingState.Open )
        {
            ApplyDrawing( DrawRequest.Sticky );

            return;
        }

        Pending = Pending with { Drawing = null };
    }

    private void ReleaseDrawToggle( long session, long timestamp )
    {
        if ( _drawTogglePress is not { TapReleased: false } press || press.Session != session )
        {
            return;
        }

        if ( !press.OwnsHold )
        {
            ChangeDrawTogglePress( null );

            return;
        }

        if ( _time.GetElapsedTime( press.Timestamp, timestamp ) < TimeSpan.FromMilliseconds( DrawToggleHoldMilliseconds ) )
        {
            ChangeDrawTogglePress( press with { TapReleased = true } );
            SettleDrawToggle( );

            return;
        }

        EndHold( );
    }

    internal void LoseDrawingShortcuts( long session )
    {
        if ( _drawTogglePress is { } press && press.Session != session )
        {
            return;
        }

        EndHold( );
    }

    // Keep ignoring repeats when this hold is refused or another drawing request replaces it.
    private void RetireDrawToggle( )
    {
        if ( _drawTogglePress is { OwnsHold: true } press )
        {
            ChangeDrawTogglePress( press.TapReleased ? null : new( press.Session, _time.GetTimestamp( ), OwnsHold: false ) );
        }
    }

    private void ChangeDrawTogglePress( DrawTogglePress? press ) => _drawTogglePress = press;
}
