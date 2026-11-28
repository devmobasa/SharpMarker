namespace SharpMarker.Interaction.Notices;

/// <summary>
/// Whether the saved onboarding state has arrived, and whether the tour was replayed before it did. Until it arrives neither the tour nor
/// a tip shows. A tour replayed while waiting keeps what it does, and the state that arrives then gives only what the tour does not own; a
/// replay once it has arrived changes nothing here. A state that arrives again, which the App never sends, merges as the first did.
/// </summary>
internal enum OnboardingLoad
{
    Waiting,
    WaitingReplayed,
    Arrived,
    ArrivedAfterReplay
}

/// <summary>What happens to the onboarding state's load.</summary>
internal enum OnboardingLoadEvent
{
    /// <summary>Replay the tour ran.</summary>
    TourReplayed,

    /// <summary>The saved state arrived from the state directory.</summary>
    StateArrived
}

/// <summary>The one transition of <see cref="OnboardingLoad"/>; a pair it does not name leaves the load as it is.</summary>
internal static class OnboardingLoads
{
    internal static OnboardingLoad After( this OnboardingLoad load, OnboardingLoadEvent change ) => (load, change) switch
    {
        (OnboardingLoad.Waiting, OnboardingLoadEvent.TourReplayed ) => OnboardingLoad.WaitingReplayed,
        (OnboardingLoad.Waiting, OnboardingLoadEvent.StateArrived ) => OnboardingLoad.Arrived,
        (OnboardingLoad.WaitingReplayed, OnboardingLoadEvent.StateArrived ) => OnboardingLoad.ArrivedAfterReplay,
        _ => load
    };

    internal static bool HasArrived( this OnboardingLoad load ) => load is OnboardingLoad.Arrived or OnboardingLoad.ArrivedAfterReplay;

    internal static bool WasReplayedFirst( this OnboardingLoad load ) => load is OnboardingLoad.WaitingReplayed or OnboardingLoad.ArrivedAfterReplay;
}
