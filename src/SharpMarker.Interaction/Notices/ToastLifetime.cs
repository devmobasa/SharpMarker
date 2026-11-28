namespace SharpMarker.Interaction.Notices;

internal abstract record ToastLifetime
{
    internal static ToastLifetime After( ToastLifetime state, ToastEvent change ) => (state, change) switch
    {
        (ToastRunning, ToastEvent.Entered entered ) => new ToastPaused( entered.Remaining ),
        (ToastPaused, ToastEvent.Left left ) => new ToastRunning( left.Deadline ),
        _ => state
    };
}

internal sealed record ToastRunning( long Deadline ) : ToastLifetime;

internal sealed record ToastPaused( TimeSpan Remaining ) : ToastLifetime;

internal abstract record ToastEvent
{
    internal sealed record Entered( TimeSpan Remaining ) : ToastEvent;

    internal sealed record Left( long Deadline ) : ToastEvent;
}
