using SharpMarker.Config;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Platform.Wayland;

namespace SharpMarker.App;

/// <summary>Owns drawing requests from the command line and the portal drawing shortcut on the overlay's owner thread.</summary>
internal sealed partial class DrawingRequestLifecycle( ShowingLifecycle showing, InteractionController controller, TimeProvider time,
    IOwnerHost host, CommandReceipts receipts, OwnerCompletionQueue<OwnerResult> completions )
{
    private readonly ShowingLifecycle _showing = showing;

    private readonly InteractionController _controller = controller;

    private readonly TimeProvider _time = time;

    private PendingShowing Pending
    {
        get => _showing.Pending;
        set => _showing.Pending = value;
    }

    /// <summary>How long a held request or a portal tap may wait for the keyboard.</summary>
    internal static readonly TimeSpan HoldAcquireLimit = TimeSpan.FromSeconds( 1 );

    /// <summary>How long after a command-line release with no hold a press is taken as that key's late press, and ignored.</summary>
    internal static readonly TimeSpan TombstoneWindow = TimeSpan.FromMilliseconds( 250 );

    /// <summary>The held request a release ends, by its generation, once the overlay applied it.</summary>
    private long? _heldGeneration;

    /// <summary>When a command-line release that found no hold arrived: the tombstone for its key's late press.</summary>
    private long? _tombstone;

    private bool HoldPending => _heldGeneration is not null || Pending.Drawing == DrawRequest.Held;

    private bool PortalToggleOwnsHold => _drawTogglePress is { OwnsHold: true };

    internal void Draw( DrawRequested request )
    {
        if ( request.ClientTime is { } clientTime && !AcceptCommandLine( request.Action, clientTime ) )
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

        var pendingPortalToggle = Pending.Drawing == DrawRequest.Held && PortalToggleOwnsHold;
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
        if ( _showing.Current is ShowingState.Open )
        {
            ApplyDrawing( wanted );

            return;
        }

        // Hidden, hiding or not yet opened: the showing to come opens passing through with this drawing; a toggle while one is pending
        // turns it off again.
        if ( _showing.ShowPassingThrough( ) )
        {
            var togglePending = Pending.Drawing == DrawRequest.Sticky || pendingPortalToggle;
            Pending = Pending with { Drawing = wanted == DrawRequest.Sticky && togglePending ? null : wanted };
        }
    }

    /// <summary>
    /// Orders the command line's separate press and release processes as well as their start times allow. A release leaves a tombstone for
    /// its key's late press when there is no hold or the portal toggle owns it. A release that started before a hold leaves that hold active.
    /// </summary>
    private bool AcceptCommandLine( DrawAction action, long clientTime )
    {
        var now = _time.GetTimestamp( );
        if ( action == DrawAction.Press )
        {
            if ( _tombstone is { } released && _time.GetElapsedTime( released, now ) <= TombstoneWindow )
            {
                _tombstone = null;

                return false;
            }

            Pending = Pending with { CliPress = clientTime };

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

        if ( Pending.CliPress is { } pressed && pressed > clientTime )
        {
            return false;
        }

        Pending = Pending with { CliPress = null };

        return true;
    }

    /// <summary>
    /// The hold ends: its release arrived, or its source can no longer deliver one. A hold still waiting for its showing just opens it
    /// passing through.
    /// </summary>
    internal void EndHold( )
    {
        ChangeDrawTogglePress( null );
        FinishHold( keepDrawing: false );
    }

    private void FinishHold( bool keepDrawing )
    {
        if ( Pending.Drawing == DrawRequest.Held )
        {
            Pending = Pending with { Drawing = null };

            return;
        }

        if ( _heldGeneration is not { } generation )
        {
            return;
        }

        _heldGeneration = null;
        var result = keepDrawing ? _controller.KeepDrawing( generation ) : _controller.ReleaseDrawing( generation );
        host.Run( result );
    }

    private void ApplyDrawing( DrawRequest wanted )
    {
        if ( wanted != DrawRequest.Held )
        {
            var command = wanted == DrawRequest.Sticky ? CommandNames.PassthroughDrawToggle : CommandNames.PassthroughDrawStroke;
            receipts.ObserveCommandRefusal( command );
            host.Run( _controller.Execute( command ) );

            return;
        }

        var (result, generation) = StartHeldDrawing( );
        host.Run( result );
        _heldGeneration = generation;
        if ( generation is null && _controller.State.Notices.Text is { } refusal )
        {
            receipts.RefuseReceipt( refusal );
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
                .ContinueWith( _ => completions.Post( new HoldDeadline( held ) ), TaskScheduler.Default );
        }
    }

    private (Outcome Result, long? Generation) StartHeldDrawing( )
    {
        if ( _drawTogglePress is not { OwnsHold: true } press )
        {
            return _controller.HoldDrawing( );
        }

        object focusDeadline = _controller.State.Clock.After( press.Timestamp, HoldAcquireLimit );
        receipts.ObserveCommandRefusal( CommandNames.PassthroughDrawToggle, focusDeadline );
        var result = _controller.Execute( CommandNames.PassthroughDrawToggle, focusDeadline );
        var drawing = _controller.State.Drawing;

        return (result, drawing.Requested == DrawRequest.Held ? drawing.Generation : null);
    }

    /// <summary>A hold that has not got the keyboard in time retires, so it can never start drawing later, as after a lock it never saw.</summary>
    internal void ExpireHold( HoldDeadline deadline )
    {
        if ( _heldGeneration == deadline.Generation && _controller.AcquiringInput )
        {
            EndHold( );
        }
    }

    internal void ResetForShowingEnd( bool reopening )
    {
        _heldGeneration = null;
        if ( !reopening )
        {
            ChangeDrawTogglePress( null );
        }
    }

    /// <summary>
    /// The first frame of a showing applies the drawing it was asked to open with, inside the passthrough that showing opened: a later
    /// request that turned that passthrough off retires it.
    /// </summary>
    internal void OpenDrawing( )
    {
        SettleDrawToggle( );

        var drawing = Pending.Drawing;
        Pending = Pending with { Drawing = null };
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
