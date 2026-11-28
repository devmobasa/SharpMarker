namespace SharpMarker.Platform.Wayland;

/// <summary>
/// What a monitor's surface shows, as a capture sees it. Only <see cref="OverlayHost.After"/> makes a frame, and
/// <see cref="OverlayHost.Take"/> holds the one it led to.
/// </summary>
internal enum HostFrame
{
    /// <summary>No buffer is attached: nothing was committed yet, or the surface dropped its frame, or a new surface took its place.</summary>
    Unmapped,

    /// <summary>The last commit shows the overlay.</summary>
    Normal,

    /// <summary>The last commit is a capture's transparent frame, which the compositor has not yet said it drew.</summary>
    HiddenCommitted,

    /// <summary>The capture's transparent frame was drawn, and no frame has replaced it.</summary>
    HiddenShown
}

/// <summary>What happens to a monitor's frame.</summary>
internal enum HostFrameEvent
{
    /// <summary>A frame that shows the overlay was committed.</summary>
    CommittedNormal,

    /// <summary>A capture's transparent frame was committed.</summary>
    CommittedTransparent,

    /// <summary>The transparent frame's callback came while a capture still hid the overlay.</summary>
    TransparentDrawn,

    /// <summary>The surface dropped its frame: unmapped for a dialog, after a terminal focus loss, or disposed; or it was replaced.</summary>
    Unmapped
}
