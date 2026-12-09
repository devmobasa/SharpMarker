using SharpMarker.Config;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.App;

internal sealed partial class ShowingLifecycle
{
    /// <summary>How long a held request or a portal tap may wait for the keyboard.</summary>
    internal static readonly TimeSpan HoldAcquireLimit = TimeSpan.FromSeconds( 1 );

    /// <summary>How long after a command-line release with no hold a press is taken as that key's late press, and ignored.</summary>
    internal static readonly TimeSpan TombstoneWindow = TimeSpan.FromMilliseconds( 250 );

    /// <summary>The held request a release ends, by its generation, once the overlay applied it.</summary>
    private long? _heldGeneration;

    /// <summary>When a command-line release that found no hold arrived: the tombstone for its key's late press.</summary>
    private long? _tombstone;

    private bool HoldPending => _heldGeneration is not null || _pending.Drawing == DrawRequest.Held;

    private bool PortalToggleOwnsHold => _drawTogglePress is { OwnsHold: true };

    public void Draw( DrawRequested request )
    {
        if ( request.ClientTime is { } time && !AcceptCommandLine( request.Action, time ) )
        {
            return;
        }

        if ( request.Action == DrawAction.Release && PortalToggleOwnsHold )
        {
            return;
        }

        if ( request.Action == DrawAction.Release )
        {
            FinishHold( keepDrawing: false );

            return;
        }

        var pendingPortalToggle = _pending.Drawing == DrawRequest.Held && PortalToggleOwnsHold;
        RetireDrawToggle( );

        var wanted = request.Action switch
        {
            DrawAction.Press => DrawRequest.Held,
            DrawAction.Stroke => DrawRequest.OneStroke,
            _ => DrawRequest.Sticky
        };

        RequestDrawing( wanted, pendingPortalToggle );
    }

    private void RequestDrawing( DrawRequest wanted, bool pendingPortalToggle = false )
    {
        if ( Current is ShowingState.Open )
        {
            ApplyDrawing( wanted );

            return;
        }

        // Hidden, hiding or not yet opened: the showing to come opens passing through with this drawing; a toggle while one is pending
        // turns it off again.
        if ( ShowPassingThrough( ) )
        {
            var togglePending = _pending.Drawing == DrawRequest.Sticky || pendingPortalToggle;
            _pending = _pending with { Drawing = wanted == DrawRequest.Sticky && togglePending ? null : wanted };
        }
    }

    /// <summary>
    /// Orders the command line's separate press and release processes as well as their start times allow. A release leaves a tombstone for
    /// its key's late press when there is no hold or the portal toggle owns it. A release that started before a hold leaves that hold active.
    /// </summary>
    private bool AcceptCommandLine( DrawAction action, long time )
    {
        var now = _time.GetTimestamp( );
        if ( action == DrawAction.Press )
        {
            if ( _tombstone is { } released && _time.GetElapsedTime( released, now ) <= TombstoneWindow )
            {
                _tombstone = null;

                return false;
            }

            _pending = _pending with { CliPress = time };

            return true;
        }

        if ( action != DrawAction.Release )
        {
            return true;
        }

        if ( !HoldPending || PortalToggleOwnsHold )
        {
            _tombstone = now;

            return false;
        }

        if ( _pending.CliPress is { } pressed && pressed > time )
        {
            return false;
        }

        _pending = _pending with { CliPress = null };

        return true;
    }

    /// <summary>
    /// The hold ends: its release arrived, or its source can no longer deliver one. A hold still waiting for its showing just opens it
    /// passing through.
    /// </summary>
    public void EndHold( )
    {
        ChangeDrawTogglePress( null );
        FinishHold( keepDrawing: false );
    }

    private void FinishHold( bool keepDrawing )
    {
        if ( _pending.Drawing == DrawRequest.Held )
        {
            _pending = _pending with { Drawing = null };

            return;
        }

        if ( _heldGeneration is not { } generation )
        {
            return;
        }

        _heldGeneration = null;
        var result = keepDrawing ? _controller.KeepDrawing( generation ) : _controller.ReleaseDrawing( generation );
        _host.Run( result );
    }

    private void ApplyDrawing( DrawRequest wanted )
    {
        if ( wanted != DrawRequest.Held )
        {
            var command = wanted == DrawRequest.Sticky ? CommandNames.PassthroughDrawToggle : CommandNames.PassthroughDrawStroke;
            _receipts.ObserveCommandRefusal( command );
            _host.Run( _controller.Execute( command ) );

            return;
        }

        var (result, generation) = StartHeldDrawing( );
        _host.Run( result );
        _heldGeneration = generation;
        if ( generation is null && _controller.State.Notices.Text is { } refusal )
        {
            _receipts.RefuseReceipt( refusal );
        }

        if ( PortalToggleOwnsHold )
        {
            if ( generation is null )
            {
                ChangeDrawTogglePress( null );
            }

            return;
        }

        if ( generation is { } held && _controller.AcquiringInput )
        {
            _ = Task
                .Delay( HoldAcquireLimit, _time )
                .ContinueWith( _ => _completions.Post( new HoldDeadline( held ) ), TaskScheduler.Default );
        }
    }

    private (Outcome Result, long? Generation) StartHeldDrawing( )
    {
        if ( _drawTogglePress is not { OwnsHold: true } press )
        {
            return _controller.HoldDrawing( );
        }

        object focusDeadline = _controller.State.Clock.After( press.Timestamp, HoldAcquireLimit );
        _receipts.ObserveCommandRefusal( CommandNames.PassthroughDrawToggle, focusDeadline );
        var result = _controller.Execute( CommandNames.PassthroughDrawToggle, focusDeadline );
        var drawing = _controller.State.Drawing;

        return (result, drawing.Requested == DrawRequest.Held ? drawing.Generation : null);
    }

    /// <summary>A hold that has not got the keyboard in time retires, so it can never start drawing later, as after a lock it never saw.</summary>
    private void ExpireHold( HoldDeadline deadline )
    {
        if ( _heldGeneration == deadline.Generation && _controller.AcquiringInput )
        {
            EndHold( );
        }
    }

    /// <summary>
    /// Shows a hidden or hiding overlay passing through, or makes the showing still to come open that way. Returns whether a showing will
    /// apply the drawing, so a refused showing leaves none behind for a later one.
    /// </summary>
    private bool ShowPassingThrough( )
    {
        if ( Current is ShowingState.FindingOutput )
        {
            _pending = _pending with { Passthrough = true };

            return true;
        }

        if ( Overlay is null )
        {
            if ( Current is not ShowingState.ShowQueued )
            {
                Show( );
            }

            _pending = _pending with { Passthrough = Current is ShowingState.ShowQueued };

            return _pending.Passthrough;
        }

        if ( Current is ShowingState.HideQueued )
        {
            Transition( new ShowingEvent.ReopenAsked( ) );
            _pending = _pending with { Passthrough = true };

            return true;
        }

        Transition( new ShowingEvent.OpeningPassthrough( true ) );

        return true;
    }

    /// <summary>
    /// The first frame of a showing applies the drawing it was asked to open with, inside the passthrough that showing opened: a later
    /// request that turned that passthrough off retires it.
    /// </summary>
    private void OpenDrawing( )
    {
        SettleDrawToggle( );

        var drawing = _pending.Drawing;
        _pending = _pending with { Drawing = null };
        if ( drawing is { } wanted && _controller.Passthrough )
        {
            ApplyDrawing( wanted );
        }
        else if ( PortalToggleOwnsHold )
        {
            ChangeDrawTogglePress( null );
        }
    }
}
