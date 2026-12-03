namespace SharpMarker.Services;

/// <summary>The listener's frame and dispatch budget, measured from the start of the request.</summary>
public readonly record struct ControlDispatchDeadline( CancellationToken Token, TimeProvider? Clock, long Started, TimeSpan Budget )
{
    public bool HasElapsed => Clock?.GetElapsedTime( Started ) >= Budget;
}
