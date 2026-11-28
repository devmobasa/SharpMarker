namespace SharpMarker.Platform.Wayland;

internal enum WaylandShellProtocol
{
    LayerShell,
    XdgShell,
}

internal static class WaylandShellProtocolSelector
{
    public static WaylandShellProtocol? Select( WaylandCapabilities capabilities, WaylandShellPreference preference = WaylandShellPreference.Auto )
    {
        switch ( preference )
        {
            case WaylandShellPreference.LayerShell:
                return capabilities.HasLayerShell ? WaylandShellProtocol.LayerShell : null;
            case WaylandShellPreference.XdgShell:
                return capabilities.HasXdgShell ? WaylandShellProtocol.XdgShell : null;
            case WaylandShellPreference.Invalid:
                return null;
            case WaylandShellPreference.Auto:
                break;
            default:
                throw new ArgumentOutOfRangeException( nameof( preference ), preference, null );
        }

        if ( capabilities.HasLayerShell )
        {
            return WaylandShellProtocol.LayerShell;
        }

        if ( capabilities.HasXdgShell )
        {
            return WaylandShellProtocol.XdgShell;
        }

        return null;
    }
}
