using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

public class WaylandShellProtocolSelectorTests
{
    [Fact]
    public void Select_PrefersLayerShellWhenBothAreAdvertised( )
    {
        var capabilities = Capabilities( layerShell: true, xdgShell: true );
        var selected = WaylandShellProtocolSelector.Select( capabilities );
        Assert.Equal( WaylandShellProtocol.LayerShell, selected );
    }

    [Fact]
    public void Select_UsesXdgShellWhenLayerShellIsUnavailable( )
    {
        var capabilities = Capabilities( layerShell: false, xdgShell: true );
        var selected = WaylandShellProtocolSelector.Select( capabilities );
        Assert.Equal( WaylandShellProtocol.XdgShell, selected );
    }

    [Fact]
    public void Select_ReturnsNullWithoutSupportedShellProtocol( )
    {
        var capabilities = Capabilities( layerShell: false, xdgShell: false );
        var selected = WaylandShellProtocolSelector.Select( capabilities );
        Assert.Null( selected );
    }

    [Fact]
    public void Select_CanForceXdgForDisplayBackedTesting( )
    {
        var capabilities = Capabilities( layerShell: true, xdgShell: true );
        var selected = WaylandShellProtocolSelector.Select( capabilities, WaylandShellPreference.XdgShell );
        Assert.Equal( WaylandShellProtocol.XdgShell, selected );
    }

    [Fact]
    public void Select_RejectsAForcedProtocolThatIsUnavailable( )
    {
        var capabilities = Capabilities( layerShell: true, xdgShell: false );
        var selected = WaylandShellProtocolSelector.Select( capabilities, WaylandShellPreference.XdgShell );
        Assert.Null( selected );
    }

    private static WaylandCapabilities Capabilities( bool layerShell, bool xdgShell ) => new( HasCompositor: true, HasShm: true, HasLayerShell: layerShell,
        HasXdgShell: xdgShell, LayerShellVersion: layerShell ? 4u : 0u, XdgShellVersion: xdgShell ? 7u : 0u );
}
