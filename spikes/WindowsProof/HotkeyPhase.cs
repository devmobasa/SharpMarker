namespace SharpMarker.WindowsProof;

/// <summary>
/// Where one held chord is between native presses and the release poll. Windows reports presses only, and with MOD_NOREPEAT a new
/// press message means the keys went up and down again, so every press first posts a release: it ends a hold still being watched and
/// clears a latch a lifecycle reset left while the chord was held, so the fresh press is never swallowed.
/// </summary>
internal abstract record HotkeyPhase
{
    private HotkeyPhase( )
    {
    }

    /// <summary>No hold is being watched; the generation is the last one used.</summary>
    internal sealed record Idle( long Generation ) : HotkeyPhase;

    /// <summary>A press was delivered and the poll watches for the first moment any key of the chord is up.</summary>
    internal sealed record Watching( long Generation ) : HotkeyPhase;

    /// <summary>The registration is gone; every later event is ignored.</summary>
    internal sealed record Retired : HotkeyPhase;

    internal static (HotkeyPhase Next, HotkeyPosts Posts) After( HotkeyPhase phase, HotkeyChange change ) => (phase, change) switch
    {
        (Retired, _ ) => (phase, HotkeyPosts.None),
        (_, HotkeyChange.Retired ) => (new Retired( ), HotkeyPosts.None),
        (Idle idle, HotkeyChange.Pressed { ChordDown: true } ) => (new Watching( idle.Generation + 1 ), HotkeyPosts.ReleasePress),
        (Idle, HotkeyChange.Pressed ) => (phase, HotkeyPosts.ReleasePressRelease),
        (Watching watching, HotkeyChange.Pressed { ChordDown: true } ) => (new Watching( watching.Generation + 1 ), HotkeyPosts.ReleasePress),
        (Watching watching, HotkeyChange.Pressed ) => (new Idle( watching.Generation ), HotkeyPosts.ReleasePressRelease),
        (Watching watching, HotkeyChange.Polled { ChordDown: false } polled ) when polled.Generation == watching.Generation =>
            (new Idle( watching.Generation ), HotkeyPosts.Release),
        (Watching watching, HotkeyChange.LifecycleReset ) => (new Idle( watching.Generation ), HotkeyPosts.None),
        _ => (phase, HotkeyPosts.None)
    };
}

/// <summary>What happens to one registered chord.</summary>
internal abstract record HotkeyChange
{
    private HotkeyChange( )
    {
    }

    /// <summary>A WM_HOTKEY arrived; ChordDown says whether the chord was still fully down when it was read.</summary>
    internal sealed record Pressed( bool ChordDown ) : HotkeyChange;

    /// <summary>The release poll read the chord for the hold it was started for.</summary>
    internal sealed record Polled( long Generation, bool ChordDown ) : HotkeyChange;

    /// <summary>Sleep, wake, lock or a session change reset the shared delivery; the poll stops.</summary>
    internal sealed record LifecycleReset : HotkeyChange;

    internal sealed record Retired : HotkeyChange;
}

/// <summary>The presses and releases to post to the shared delivery, in order.</summary>
internal enum HotkeyPosts
{
    None,
    Release,
    ReleasePress,
    ReleasePressRelease
}
