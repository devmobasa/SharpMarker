namespace SharpMarker.Interaction.Operations;

/// <summary>
/// Where an admitted operation's identity stands. A live one may complete. A cancel requested waits for its worker to stop and rejects
/// its late result. A hidden one was kept by a hide: it has no deadline and owns its outcome until its worker answers; one kept to finish
/// hidden holds nothing once its own time limit has passed, so a hung one cannot keep the overlay from showing again. A cancel requested
/// before or after a hide keeps both. A retired identity has left the table and never authorizes a completion again.
/// </summary>
internal enum OperationEntryState
{
    Live,
    CancelRequested,
    Hidden,
    HiddenCancelRequested,
    Retired
}

/// <summary>What happens to an operation's identity.</summary>
internal enum OperationEntryEvent
{
    /// <summary>The user cancelled it; its worker stops.</summary>
    RequestCancel,

    /// <summary>A hide kept it until its worker answers.</summary>
    Hide,

    /// <summary>Its worker answered.</summary>
    Complete,

    /// <summary>It was cancelled, replaced by a new start of its slot, or dropped by a hide.</summary>
    Cancel,

    /// <summary>Its deadline came.</summary>
    Expire
}

/// <summary>The one transition of <see cref="OperationEntryState"/>. Every pair has an answer; a retired identity stays retired.</summary>
internal static class OperationEntries
{
    internal static OperationEntryState After( this OperationEntryState state, OperationEntryEvent change ) => (state, change) switch
    {
        (OperationEntryState.Retired, _ ) => OperationEntryState.Retired,
        (_, OperationEntryEvent.Complete or OperationEntryEvent.Cancel or OperationEntryEvent.Expire ) => OperationEntryState.Retired,
        (OperationEntryState.Live, OperationEntryEvent.RequestCancel ) => OperationEntryState.CancelRequested,
        (OperationEntryState.Hidden, OperationEntryEvent.RequestCancel ) => OperationEntryState.HiddenCancelRequested,
        (OperationEntryState.Live, OperationEntryEvent.Hide ) => OperationEntryState.Hidden,
        (OperationEntryState.CancelRequested, OperationEntryEvent.Hide ) => OperationEntryState.HiddenCancelRequested,
        _ => state
    };

    /// <summary>The user cancelled it, so its worker's answer is rejected.</summary>
    internal static bool IsCancelRequested( this OperationEntryState state ) =>
        state is OperationEntryState.CancelRequested or OperationEntryState.HiddenCancelRequested;

    /// <summary>A hide kept it, so it has no deadline.</summary>
    internal static bool IsHidden( this OperationEntryState state ) => state is OperationEntryState.Hidden or OperationEntryState.HiddenCancelRequested;
}
