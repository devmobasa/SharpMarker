using SharpMarker.Config;

namespace SharpMarker.Interaction.Notices;

internal abstract record DecisionState
{
    internal static DecisionState After( DecisionState state, DecisionEvent change ) => (state, change) switch
    {
        (_, DecisionEvent.Removed or DecisionEvent.Answered ) => new DecisionGone( ),
        (DecisionGone, DecisionEvent.Found ) => new DecisionShowing( ),
        (DecisionShowing, DecisionEvent.ConfirmedRequested request ) => new DecisionConfirming( request.Action ),
        (DecisionConfirming, DecisionEvent.Kept or DecisionEvent.Changed ) => new DecisionShowing( ),
        (DecisionShowing or DecisionConfirming, DecisionEvent.Deferred later ) => new DecisionDeferred( later.Policy ),
        (DecisionDeferred, DecisionEvent.Reopened ) => new DecisionShowing( ),
        (DecisionDeferred { Policy: DecisionLater.UntilNextOpening }, DecisionEvent.Opened ) => new DecisionShowing( ),
        (DecisionDeferred { Policy: DecisionLater.UntilChanged }, DecisionEvent.Changed ) => new DecisionShowing( ),
        _ => state
    };
}

internal sealed record DecisionShowing : DecisionState;

internal sealed record DecisionConfirming( int Action ) : DecisionState;

internal sealed record DecisionDeferred( DecisionLater Policy ) : DecisionState;

internal sealed record DecisionGone : DecisionState;

internal abstract record DecisionEvent
{
    internal sealed record ConfirmedRequested( int Action ) : DecisionEvent;

    internal sealed record Kept : DecisionEvent;

    internal sealed record Deferred( DecisionLater Policy ) : DecisionEvent;

    internal sealed record Reopened : DecisionEvent;

    internal sealed record Opened : DecisionEvent;

    internal sealed record Changed : DecisionEvent;

    internal sealed record Answered : DecisionEvent;

    internal sealed record Removed : DecisionEvent;

    internal sealed record Found : DecisionEvent;
}
