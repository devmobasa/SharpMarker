using SharpMarker.Domain;
using SharpMarker.Interaction.Presentation;

namespace SharpMarker.Interaction.Commands;

/// <summary>What a held eraser brings back when its hold ends: the tool, the sticky note's arm and the presentation mode from before it.</summary>
internal readonly record struct RestoreTarget( Tool Tool, bool Note, PresentationMode Mode );

/// <summary>
/// Where a held eraser has got to: no hold, or one that remembers what to bring back and either waits, while a contact goes on or Presenter
/// mode's lock holds, or has taken over as the eraser. Who still holds it is kept beside it: holders without a hold are suppressed by a choice
/// made meanwhile, and a hold without holders ends at the next gap between contacts. <see cref="After"/> is its only transition: an event
/// that does not apply in a state leaves it as it is.
/// </summary>
internal abstract record EraserHold
{
    internal static readonly EraserHold None = new NoHold( );

    /// <summary>What the hold brings back; none without a hold.</summary>
    internal RestoreTarget? Before => this is RememberedHold held ? held.Target : null;

    internal EraserHold After( EraserHoldEvent change ) => (this, change) switch
    {
        (NoHold, EraserHoldEvent.Held held ) => new WaitingHold( held.Before ),
        (WaitingHold waiting, EraserHoldEvent.TookOver ) => new ErasingHold( waiting.Target ),
        (RememberedHold held, EraserHoldEvent.ModeAfter after ) => held with { Target = held.Target with { Mode = after.Mode } },
        (RememberedHold held, EraserHoldEvent.Forgot forgot ) when held.Target.Mode == forgot.Mode =>
            held with { Target = held.Target with { Mode = PresentationMode.None } },
        (_, EraserHoldEvent.Ended ) => None,
        _ => this
    };

    private sealed record NoHold : EraserHold;
}

/// <summary>A hold that remembers what it brings back.</summary>
internal abstract record RememberedHold( RestoreTarget Target ) : EraserHold;

/// <summary>Held, but not yet the eraser: a contact goes on, or Presenter mode's lock holds.</summary>
internal sealed record WaitingHold( RestoreTarget Target ) : RememberedHold( Target );

/// <summary>The eraser has taken over, and brings its target back when the hold ends.</summary>
internal sealed record ErasingHold( RestoreTarget Target ) : RememberedHold( Target );

/// <summary>What happens to a held eraser.</summary>
internal abstract record EraserHoldEvent
{
    internal static readonly EraserHoldEvent TakeOver = new TookOver( );

    internal static readonly EraserHoldEvent End = new Ended( );

    /// <summary>The first holder arrived, with what it will bring back.</summary>
    internal sealed record Held( RestoreTarget Before ) : EraserHoldEvent;

    /// <summary>A gap between contacts came with the lock off: the eraser takes over.</summary>
    internal sealed record TookOver : EraserHoldEvent;

    /// <summary>The hold brings <see cref="Mode"/> back when it ends, as the Laser Presenter mode turns on while it is held.</summary>
    internal sealed record ModeAfter( PresentationMode Mode ) : EraserHoldEvent;

    /// <summary><see cref="Mode"/> must not come back when the hold ends, as the Laser Presenter mode takes away as it ends.</summary>
    internal sealed record Forgot( PresentationMode Mode ) : EraserHoldEvent;

    /// <summary>The hold ended: its last holder went, or a choice was made meanwhile.</summary>
    internal sealed record Ended : EraserHoldEvent;
}
