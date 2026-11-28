namespace SharpMarker.Platform.Wayland;

/// <summary>How the overlay asks for the keyboard: see <see cref="OverlaySurface.Keyboard"/>.</summary>
internal enum OverlayKeyboard
{
    Normal,
    OnDemand,
    Exclusive,
    None
}
