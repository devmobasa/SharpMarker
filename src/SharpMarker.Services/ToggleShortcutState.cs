namespace SharpMarker.Services;

/// <summary>
/// The toggle shortcut as the desktop portal last described it: whether it is bound, the trigger asked for, and why binding failed. The
/// daemon reports it with the commands it received.
/// </summary>
public sealed record ToggleShortcutState( bool Bound, string PreferredTrigger, string? Failure )
{
    public bool Registered { get; init; }

    public string? TriggerDescription { get; init; }
}
