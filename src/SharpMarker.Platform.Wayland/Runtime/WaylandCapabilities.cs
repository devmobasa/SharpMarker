namespace SharpMarker.Platform.Wayland;

internal readonly record struct WaylandCapabilities(
    bool HasCompositor,
    bool HasShm,
    bool HasLayerShell,
    bool HasXdgShell,
    uint LayerShellVersion,
    uint XdgShellVersion )
{
    public bool SupportsOverlayProtocol => HasLayerShell || HasXdgShell;
}
