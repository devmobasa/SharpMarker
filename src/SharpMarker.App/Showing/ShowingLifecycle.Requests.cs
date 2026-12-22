using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.App;

internal sealed partial class ShowingLifecycle
{
    /// <summary>A daemon control request: show, show or hide, passthrough on or off, or its drawing.</summary>
    public void Control( OwnerResult request )
    {
        switch ( request )
        {
            case ToggleRequested toggle:
                Toggle( toggle );

                break;
            case PassthroughRequested:
                Passthrough( );

                break;
            case DrawRequested draw:
                Draw( draw );

                break;
            case CommandRequested command:
                RequestCommand( command.Name );

                break;
            case HoldDeadline deadline:
                Drawing.ExpireHold( deadline );

                break;
            case ShowRequested:
                _questions?.KeepShowing( );
                Show( );

                break;
            default:
                Show( );

                break;
        }
    }

    /// <summary>
    /// A show is asked of a showing not wanted, which cancels a hide or an exit queued; a newer show during an output lookup replaces that
    /// lookup with a fresh one. Any other wanted showing stays as it is.
    /// </summary>
    private void Show( )
    {
        if ( ShouldAskShow( ) )
        {
            Transition( new ShowingEvent.ShowAsked( ) );
        }
    }

    private bool ShouldAskShow( ) => Current is ShowingState.FindingOutput || !Current.WantsShowing;

    /// <summary>
    /// Shows a hidden or hiding overlay passing through, or makes the showing still to come open that way. Returns whether a showing will
    /// apply the drawing, so a refused showing leaves none behind for a later one.
    /// </summary>
    internal bool ShowPassingThrough( )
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

    public void Draw( DrawRequested request ) => Drawing.Draw( request );

    public void DrawToggle( bool pressed, long session, long timestamp ) => Drawing.DrawToggle( pressed, session, timestamp );

    public void LoseDrawingShortcuts( long session ) => Drawing.LoseDrawingShortcuts( session );

    public void EndHold( ) => Drawing.EndHold( );

    public TimeSpan? NextDelay( ) => Drawing.NextDelay( );

    /// <summary>
    /// <c>wayscriber --passthrough</c> turns passthrough on or off in the overlay shown, or shows a hidden overlay with it on. Bound to a
    /// compositor key, it toggles passthrough from anywhere, as the overlay's own key cannot while passthrough leaves it no keyboard.
    /// </summary>
    public void Passthrough( )
    {
        if ( _controller.ScreenQuestionCommandRefusal( CommandNames.TogglePassthrough, _controller.UiText ) is { } refusal )
        {
            _receipts.RefuseReceipt( refusal );
            _controller.Tell( refusal );
            Overlay?.RequestFrame( );

            return;
        }

        if ( Current is ShowingState.FindingOutput )
        {
            _pending = _pending with { Passthrough = !_pending.Passthrough };

            return;
        }

        if ( Overlay is not { } overlay )
        {
            // Behind a show still pending, as for two requests drained together, the request turns passthrough on or off for that show.
            if ( Current is ShowingState.ShowQueued )
            {
                _pending = _pending with { Passthrough = !_pending.Passthrough };

                return;
            }

            Show( );
            _pending = _pending with { Passthrough = Current is ShowingState.ShowQueued };

            return;
        }

        // An overlay about to hide hides first, with all its cleanup, and then shows again in passthrough, as a hidden one would; a request
        // after that turns passthrough on or off for the showing to come.
        if ( Current is ShowingState.HideQueued hiding )
        {
            // Later controls resolve against the pending showing, while the hide still runs first.
            _pending = _pending with { Passthrough = !hiding.Reopen || !_pending.Passthrough };
            Transition( new ShowingEvent.ReopenAsked( ) );

            return;
        }

        // A showing whose first frame has yet to decide it: the request turns its passthrough on or off.
        if ( Current is ShowingState.Opening opening )
        {
            Transition( new ShowingEvent.OpeningPassthrough( !opening.Passthrough ) );

            return;
        }

        // Across monitors, a request while any monitor passes input through ends it on every one; only one with none turns it on, for the
        // toolbar's monitor. A monitor left in passthrough elsewhere is never out of reach of the shortcut.
        if ( overlay.PassesThroughElsewhere )
        {
            overlay.EndPassthroughElsewhere( );
            if ( !_controller.Passthrough )
            {
                return;
            }
        }

        foreach ( var effect in _controller.Execute( CommandNames.TogglePassthrough )
                     .Effects )
        {
            _host.Effects( effect );
        }

        overlay.RequestFrame( );
    }

    public void Toggle( ToggleRequested request )
    {
        // A hide under way, by an exit or another toggle, already does what this toggle asks: the toggle agrees with it and sends nothing,
        // leaving the pending token and frozen opening as they are. Only an explicit show cancels a pending exit.
        if ( Current is ShowingState.HideQueued { Reopen: false } )
        {
            return;
        }

        var action = _daemonPolicy!.Toggle( request.Timestamp, Current.WantsShowing );
        if ( action != DaemonAction.None )
        {
            if ( AnswerQuestion( ) )
            {
                return;
            }

            var show = action == DaemonAction.Show;
            if ( !show && TryRefuseEndingSettings( ) )
            {
                return;
            }

            _pending = _pending with { Frozen = request.Frozen && show, ActivationToken = show ? request.ActivationToken : null };
            if ( show )
            {
                Transition( new ShowingEvent.ShowAsked( ) );
            }
            else
            {
                // As an exit does, the hide queued makes failures from here on wait for the next showing, not the overlay about to hide.
                Transition( new ShowingEvent.ToggleHid( ) );
                DropCommands( ReceivedCommandRefusal.Hidden );
            }
        }
    }

    public bool AnswerQuestion( ) => _questions?.Mark( ) == true;

    public void Stop( ) => Transition( new ShowingEvent.StopAsked( ) );

    public bool CanYield( ) => Overlay is null && !Current.WantsShowing && _hooks.Display?.HasEnded == true;

    public void AdoptTrayBoard( )
    {
        // A deliberate tray choice owns the session even before a surface has ever been mapped.
        RecordActivation( sessionOwned: true, modeApplied: true );
        _hooks.SessionOwned( );

        if ( Overlay is null || Current is ShowingState.Opening )
        {
            _controller.DeferAutomaticTour( );
        }

        // Choosing a board from the tray while hidden shows the overlay on it.
        if ( Overlay is null )
        {
            Show( );
        }
    }
}
