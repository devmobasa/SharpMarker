namespace SharpMarker.Interaction.Presentation;

/// <summary>What the user asked passthrough's drawing to do.</summary>
public enum DrawRequest
{
    /// <summary>No drawing: input reaches the desktop once nothing on the overlay still holds it.</summary>
    Off,

    /// <summary>Drawing while a key is held, from a portal shortcut or the command line; its release passes input through again.</summary>
    Held,

    /// <summary>Drawing until the user turns it off: the chip, the toggle, Escape or leaving passthrough.</summary>
    Sticky,

    /// <summary>Drawing one action, then passing input through again.</summary>
    OneStroke
}

/// <summary>
/// Light mode's drawing request. Every request replaces the last with the next generation, so a release or a deferred step of an older
/// request never acts on a newer one.
/// </summary>
public readonly record struct PassthroughDrawing( DrawRequest Requested, long Generation );
