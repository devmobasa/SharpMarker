using System.Collections.Frozen;
using System.Collections.Immutable;
using Wayscriber.Interaction.Names;

namespace Wayscriber.Services.Diagnostics;

/// <summary>
/// What each Wayland global Wayscriber binds is for. The platform layer lists the globals it binds; this table only explains them, and a
/// test keeps the two lists equal.
/// </summary>
public static class WaylandProtocolCatalog
{
    private static readonly FrozenDictionary<string, (DoctorNeed Need, ImmutableArray<DoctorFeature> Features)> Entries =
        new Dictionary<string, (DoctorNeed, ImmutableArray<DoctorFeature>)>( StringComparer.Ordinal )
        {
            [WaylandInterfaceNames.WlCompositor] = (DoctorNeed.Required, [DoctorFeature.Overlay]),
            [WaylandInterfaceNames.WlShm] = (DoctorNeed.Required, [DoctorFeature.Buffers]),
            [WaylandInterfaceNames.ZwlrLayerShellV1] = (DoctorNeed.Alternative, [DoctorFeature.Overlay]),
            [WaylandInterfaceNames.XdgWmBase] = (DoctorNeed.Alternative, [DoctorFeature.OverlayFallback]),
            [WaylandInterfaceNames.WlOutput] = (DoctorNeed.Optional, [DoctorFeature.Monitors]),
            [WaylandInterfaceNames.ZxdgOutputManagerV1] = (DoctorNeed.Optional, [DoctorFeature.MonitorGeometry]),
            [WaylandInterfaceNames.WlSeat] = (DoctorNeed.Optional, [DoctorFeature.Input]),
            [WaylandInterfaceNames.XdgActivationV1] = (DoctorNeed.Optional, [DoctorFeature.Activation]),
            [WaylandInterfaceNames.WpCursorShapeManagerV1] = (DoctorNeed.Optional, [DoctorFeature.CursorShapes]),
            [WaylandInterfaceNames.ZwpTextInputManagerV3] = (DoctorNeed.Optional, [DoctorFeature.InputMethods]),
            [WaylandInterfaceNames.WpFractionalScaleManagerV1] = (DoctorNeed.Optional, [DoctorFeature.FractionalScaling]),
            [WaylandInterfaceNames.WpViewporter] = (DoctorNeed.Optional, [DoctorFeature.FractionalScaling]),
            [WaylandInterfaceNames.WpPresentation] = (DoctorNeed.Optional, [DoctorFeature.FrameTiming]),
            [WaylandInterfaceNames.ExtImageCopyCaptureManagerV1] = (DoctorNeed.Optional, [DoctorFeature.ScreenCapture]),
            [WaylandInterfaceNames.ExtOutputImageCaptureSourceManagerV1] = (DoctorNeed.Optional, [DoctorFeature.ScreenCapture]),
            [WaylandInterfaceNames.ZwlrScreencopyManagerV1] = (DoctorNeed.Optional, [DoctorFeature.ScreenCapture]),
            [WaylandInterfaceNames.ZwpPointerGesturesV1] = (DoctorNeed.Optional, [DoctorFeature.TouchpadPinch]),
            [WaylandInterfaceNames.ZwpTabletManagerV2] = (DoctorNeed.Optional, [DoctorFeature.Tablet]),
            [WaylandInterfaceNames.ZwlrVirtualPointerManagerV1] = (DoctorNeed.Optional, [DoctorFeature.ScrollPassthrough]),
            [WaylandInterfaceNames.OrgKdeKwinFakeInput] = (DoctorNeed.Optional, [DoctorFeature.ScrollPassthrough])
        }.ToFrozenDictionary( StringComparer.Ordinal );

    /// <summary>The interfaces this table explains.</summary>
    public static IEnumerable<string> Interfaces => Entries.Keys;

    /// <summary>
    /// One row per bound interface, in the platform layer's order, with the version the compositor advertises. An interface this table
    /// does not know is listed as optional with no features.
    /// </summary>
    public static DoctorWayland Reached( IEnumerable<string> bound, IReadOnlyDictionary<string, uint> advertised )
    {
        ArgumentNullException.ThrowIfNull( bound );
        ArgumentNullException.ThrowIfNull( advertised );

        return new( DoctorReach.Reached, null, [.. bound.Select( name => Protocol( name, advertised ) )] );
    }

    private static DoctorProtocol Protocol( string name, IReadOnlyDictionary<string, uint> advertised )
    {
        var (need, features) = Entries.GetValueOrDefault( name, (DoctorNeed.Optional, []) );
        uint? version = advertised.TryGetValue( name, out var offered ) ? offered : null;

        return new( name, version, need, features );
    }
}
