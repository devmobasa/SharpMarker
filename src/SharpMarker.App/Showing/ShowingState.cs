using SharpMarker.Platform.Wayland;
using SharpMarker.Services;

namespace SharpMarker.App;

/// <summary>
/// Where the overlay's showing stands. A show or hide that was asked waits for the end of the owner step; until then requests resolve
/// against it. Only <see cref="After"/> makes a state, so it is the one writer of the showing. Every state takes every request from outside
/// (show, toggle, exit, stop). A change a state never takes throws: those are the steps the lifecycle sends itself, each just after it
/// checked the state.
/// </summary>
internal abstract record ShowingState
{
    private ShowingState( )
    {
    }

    /// <summary>The overlay this showing holds; null while none is made.</summary>
    internal virtual WaylandOverlayRuntime? Overlay => null;

    /// <summary>
    /// Whether a showing is wanted: one is queued, finding its output, opening or open, or a reopening follows the hide queued. A toggle
    /// hides a showing that is wanted and shows one that is not, except that it leaves a hide queued without a reopening, by an exit or
    /// another toggle, as it is; a show is asked only of a showing not wanted, so a show, a command, a draw request or a tray board choice
    /// cancels such a hide.
    /// </summary>
    internal bool WantsShowing => this switch
    {
        ShowQueued or FindingOutput or Opening or Open => true,
        HideQueued hiding => hiding.Reopen,
        Stopped stopped => stopped.Showing.WantsShowing,
        _ => false
    };

    /// <summary>
    /// Whether the user still waits for the overlay: a showing is wanted, and its overlay has not taken input yet. Then a failure is told; one
    /// after a hide or a stop is not.
    /// </summary>
    internal bool IsAwaited => this is not Stopped && WantsShowing && Overlay?.HasActivated != true;

    internal QuestionShowing QuestionStatus => this switch
    {
        Hidden => QuestionShowing.Hidden,
        Open { Finished: true } => QuestionShowing.Ready,
        Stopped => QuestionShowing.Stopped,
        _ => QuestionShowing.Opening
    };

    /// <summary>The state <paramref name="change"/> leads to.</summary>
    internal abstract ShowingState After( ShowingEvent change );

    private ShowingState Refuse( ShowingEvent change )
    {
        throw new InvalidOperationException( $"A showing cannot take {change.GetType( ).Name} while {GetType( ).Name}." );
    }

    /// <summary>
    /// The showing an overlay returns to when the hide queued for it is cancelled or applied: open, with its opening finished or not as it was,
    /// or still opening.
    /// </summary>
    private static ShowingState Resumed( WaylandOverlayRuntime overlay, bool? passthrough, bool finished ) =>
        passthrough is { } wanted ? new Opening( overlay, wanted ) : new Open( overlay, finished );

    private static bool ShouldCountHide( ShowingEvent change ) => change is not ShowingEvent.ExitAsked { CountTourHide: false };

    /// <summary>No overlay, and nothing asked of one.</summary>
    internal sealed record Hidden : ShowingState
    {
        internal override ShowingState After( ShowingEvent change ) => change switch
        {
            ShowingEvent.ShowAsked => new ShowQueued( ),
            ShowingEvent.ToggleHid or ShowingEvent.ExitAsked => new HideQueued( null, null, false, CountTourHide: ShouldCountHide( change ) ),
            ShowingEvent.ReopenDropped or ShowingEvent.Applied or ShowingEvent.LookupCancelled or ShowingEvent.OverlayGone => this,
            ShowingEvent.LookupStarted started => new FindingOutput( started.Id, started.Stop ),
            ShowingEvent.OverlayCreated created => new Opening( created.Overlay, created.Passthrough ),
            ShowingEvent.StopAsked => new Stopped( this ),
            _ => Refuse( change )
        };
    }

    /// <summary>A show applies at the end of the step.</summary>
    internal sealed record ShowQueued : ShowingState
    {
        internal override ShowingState After( ShowingEvent change ) => change switch
        {
            ShowingEvent.ShowAsked or ShowingEvent.ReopenDropped or ShowingEvent.LookupCancelled or ShowingEvent.OverlayGone => this,
            ShowingEvent.ToggleHid or ShowingEvent.ExitAsked => new HideQueued( null, null, false, CountTourHide: ShouldCountHide( change ) ),
            ShowingEvent.Applied => new Hidden( ),
            ShowingEvent.OverlayCreated created => new Opening( created.Overlay, created.Passthrough ),
            ShowingEvent.StopAsked => new Stopped( this ),
            _ => Refuse( change )
        };
    }

    /// <summary>
    /// The compositor is asked which output has focus, for the showing <paramref name="Id"/>; <paramref name="Stop"/> ends the lookup. A
    /// request that changes the showing leaves this state as it would leave a hidden one: a newer show queues a fresh lookup, a hide or an exit
    /// queues a hide with no overlay, and a stop stops it hidden. The lifecycle's writer cancels and disposes the lookup of a state it leaves.
    /// </summary>
    internal sealed record FindingOutput( long Id, CancellationTokenSource Stop ) : ShowingState
    {
        internal override ShowingState After( ShowingEvent change ) => change switch
        {
            ShowingEvent.ShowAsked => new ShowQueued( ),
            ShowingEvent.ToggleHid or ShowingEvent.ExitAsked => new HideQueued( null, null, false, CountTourHide: ShouldCountHide( change ) ),
            ShowingEvent.ReopenDropped or ShowingEvent.Applied or ShowingEvent.OverlayGone => this,
            ShowingEvent.LookupCancelled => new Hidden( ),
            ShowingEvent.StopAsked => new Stopped( new Hidden( ) ),
            _ => Refuse( change )
        };
    }

    /// <summary>
    /// The overlay is made; its first frame has not run the opening yet, which decides <paramref name="Passthrough"/>. A show asked of it
    /// changes nothing.
    /// </summary>
    internal sealed record Opening( WaylandOverlayRuntime Runtime, bool Passthrough ) : ShowingState
    {
        internal override WaylandOverlayRuntime? Overlay => Runtime;

        internal override ShowingState After( ShowingEvent change ) => change switch
        {
            ShowingEvent.ShowAsked or ShowingEvent.ReopenDropped or ShowingEvent.Applied or ShowingEvent.LookupCancelled => this,
            ShowingEvent.ToggleHid or ShowingEvent.ExitAsked => new HideQueued( Runtime, Passthrough, false, CountTourHide: ShouldCountHide( change ) ),
            ShowingEvent.OpeningPassthrough passthrough => this with { Passthrough = passthrough.Wanted },
            ShowingEvent.OpeningDecided => new Open( Runtime, false ),
            ShowingEvent.OverlayGone => new Hidden( ),
            ShowingEvent.StopAsked => new Stopped( this ),
            _ => Refuse( change )
        };
    }

    /// <summary>
    /// The overlay shows, its first frame's opening decided. <paramref name="Finished"/> once that opening ran to its end and told the failures
    /// held for it; App failures toast at once from then on. A show asked of it changes nothing.
    /// </summary>
    internal sealed record Open( WaylandOverlayRuntime Runtime, bool Finished ) : ShowingState
    {
        internal override WaylandOverlayRuntime? Overlay => Runtime;

        internal override ShowingState After( ShowingEvent change ) => change switch
        {
            ShowingEvent.ShowAsked or ShowingEvent.ReopenDropped or ShowingEvent.Applied or ShowingEvent.LookupCancelled => this,
            ShowingEvent.ToggleHid or ShowingEvent.ExitAsked => new HideQueued( Runtime, null, false, Finished, ShouldCountHide( change ) ),
            ShowingEvent.OpeningFinished when !Finished => this with { Finished = true },
            ShowingEvent.OverlayGone => new Hidden( ),
            ShowingEvent.StopAsked => new Stopped( this ),
            _ => Refuse( change )
        };
    }

    /// <summary>
    /// A hide applies at the end of the step, also with no overlay made, as an exit asks. <paramref name="Passthrough"/> is the opening an
    /// overlay had yet to run; <paramref name="Reopen"/> shows again after the hide, as a request behind it asked. A show cancels the hide,
    /// and the overlay goes on as before, its opening <paramref name="Finished"/> as it was, since it does not run again.
    /// </summary>
    internal sealed record HideQueued( WaylandOverlayRuntime? Runtime, bool? Passthrough, bool Reopen, bool Finished = false,
        bool CountTourHide = true ) : ShowingState
    {
        internal override WaylandOverlayRuntime? Overlay => Runtime;

        internal override ShowingState After( ShowingEvent change ) => change switch
        {
            ShowingEvent.ShowAsked => Runtime is { } overlay ? Resumed( overlay, Passthrough, Finished ) : new ShowQueued( ),
            ShowingEvent.Applied => Runtime is { } overlay ? Resumed( overlay, Passthrough, Finished ) : new Hidden( ),
            ShowingEvent.ToggleHid or ShowingEvent.ReopenDropped => this with { Reopen = false },
            ShowingEvent.ExitAsked or ShowingEvent.LookupCancelled => this,
            ShowingEvent.ReopenAsked when Runtime is not null => this with { Reopen = true },
            ShowingEvent.OverlayCreated created when Runtime is null => this with { Runtime = created.Overlay, Passthrough = created.Passthrough },
            ShowingEvent.OpeningDecided when Passthrough is not null => this with { Passthrough = null },
            ShowingEvent.OverlayGone => new HideQueued( null, null, Reopen, CountTourHide: CountTourHide ),
            ShowingEvent.StopAsked => new Stopped( this ),
            _ => Refuse( change )
        };
    }

    /// <summary>
    /// The owner loop stops. It keeps the showing it stopped: requests drained after the stop still resolve against it, as they always have,
    /// while nothing shows, hides or opens again.
    /// </summary>
    internal sealed record Stopped( ShowingState Showing ) : ShowingState
    {
        internal override WaylandOverlayRuntime? Overlay => Showing.Overlay;

        internal override ShowingState After( ShowingEvent change ) => change is ShowingEvent.StopAsked ? this : new Stopped( Showing.After( change ) );
    }
}

/// <summary>What happens to the overlay's showing.</summary>
internal abstract record ShowingEvent
{
    private ShowingEvent( )
    {
    }

    /// <summary>A show was asked and the daemon policy took it, or a toggle showed.</summary>
    internal sealed record ShowAsked : ShowingEvent;

    /// <summary>A toggle hid: a reopening asked before it is dropped.</summary>
    internal sealed record ToggleHid : ShowingEvent;

    /// <summary>An exit, or the overlay asking to close, hides the daemon; a reopening asked before it stays.</summary>
    internal sealed record ExitAsked( bool CountTourHide = true ) : ShowingEvent;

    /// <summary>A request behind a pending hide shows again after it.</summary>
    internal sealed record ReopenAsked : ShowingEvent;

    /// <summary>An exit command drops the reopening behind a pending hide.</summary>
    internal sealed record ReopenDropped : ShowingEvent;

    /// <summary>The end of the owner step takes the show or hide that was asked.</summary>
    internal sealed record Applied : ShowingEvent
    {
        /// <summary>The one change every owner step makes, made once, so a settled step allocates nothing.</summary>
        internal static Applied Step { get; } = new( );
    }

    /// <summary>A show asks the compositor for the focused output, for the showing <paramref name="Id"/>.</summary>
    internal sealed record LookupStarted( long Id, CancellationTokenSource Stop ) : ShowingEvent;

    /// <summary>The focused-output lookup, if any, is cancelled or answered.</summary>
    internal sealed record LookupCancelled : ShowingEvent;

    /// <summary>The overlay is made; its opening is to turn passthrough on when <paramref name="Passthrough"/>.</summary>
    internal sealed record OverlayCreated( WaylandOverlayRuntime Overlay, bool Passthrough ) : ShowingEvent;

    /// <summary>A request before the first frame wants that frame's opening to turn passthrough on or off.</summary>
    internal sealed record OpeningPassthrough( bool Wanted ) : ShowingEvent;

    /// <summary>The first frame's opening decided passthrough.</summary>
    internal sealed record OpeningDecided : ShowingEvent;

    /// <summary>The first frame's opening ran to its end; it tells the failures held for it.</summary>
    internal sealed record OpeningFinished : ShowingEvent;

    /// <summary>The overlay was disposed: hidden, failed to show or unmapped at shutdown.</summary>
    internal sealed record OverlayGone : ShowingEvent;

    /// <summary>The owner loop is to stop.</summary>
    internal sealed record StopAsked : ShowingEvent;
}
