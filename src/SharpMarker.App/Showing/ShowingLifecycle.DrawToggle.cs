using SharpMarker.Interaction.Presentation;

namespace SharpMarker.App;

/// <summary>The portal's drawing key is down. A press time is kept only while this press owns the drawing hold.</summary>
internal readonly record struct DrawTogglePress( long Session, long? StartedAt );

internal sealed partial class ShowingLifecycle
{
    private const int DrawToggleHoldMilliseconds = 250;

    private DrawTogglePress? _drawTogglePress;

    public void DrawToggle( bool pressed, long session, long timestamp )
    {
        if ( !pressed )
        {
            ReleaseDrawToggle( session, timestamp );

            return;
        }

        if ( _drawTogglePress?.Session == session && !HasCancelledDrawToggleHold( ) )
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

    // Escape, the chip and keyboard loss can end drawing without a portal release.
    private bool HasCancelledDrawToggleHold( ) => Current is ShowingState.Open && _drawTogglePress?.StartedAt is not null &&
                                                  _heldGeneration is not null && _controller.State.Drawing.Requested == DrawRequest.Off;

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
        if ( _drawTogglePress is not { } press || press.Session != session )
        {
            return;
        }

        ChangeDrawTogglePress( null );
        if ( press.StartedAt is { } start )
        {
            var elapsed = _time.GetElapsedTime( start, timestamp );
            FinishHold( keepDrawing: elapsed < TimeSpan.FromMilliseconds( DrawToggleHoldMilliseconds ) );
        }
    }

    public void LoseDrawingShortcuts( long session )
    {
        if ( _drawTogglePress is { } press && press.Session != session )
        {
            return;
        }

        ChangeDrawTogglePress( null );
        EndHold( );
    }

    // Keep ignoring repeats for a deadline or a drawing request that replaced this hold.
    private void RetireDrawToggle( )
    {
        if ( _drawTogglePress is { StartedAt: not null } press )
        {
            ChangeDrawTogglePress( press with { StartedAt = null } );
        }
    }

    private void ChangeDrawTogglePress( DrawTogglePress? press ) => _drawTogglePress = press;
}
