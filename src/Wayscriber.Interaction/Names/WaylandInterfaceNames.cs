namespace Wayscriber.Interaction.Names;

/// <summary>
/// The Wayland interfaces the platform layer binds, by the names compositors advertise them under. The diagnostics report in Services
/// explains each one; Interaction is the lowest project both may reference, so the names are declared here once.
/// </summary>
public static class WaylandInterfaceNames
{
    public const string WlCompositor = "wl_compositor";

    public const string WlShm = "wl_shm";

    public const string ZwlrLayerShellV1 = "zwlr_layer_shell_v1";

    public const string XdgWmBase = "xdg_wm_base";

    public const string WlOutput = "wl_output";

    public const string ZxdgOutputManagerV1 = "zxdg_output_manager_v1";

    public const string WlSeat = "wl_seat";

    public const string XdgActivationV1 = "xdg_activation_v1";

    public const string WpCursorShapeManagerV1 = "wp_cursor_shape_manager_v1";

    public const string ZwpTextInputManagerV3 = "zwp_text_input_manager_v3";

    public const string WpFractionalScaleManagerV1 = "wp_fractional_scale_manager_v1";

    public const string WpViewporter = "wp_viewporter";

    public const string WpPresentation = "wp_presentation";

    public const string ExtImageCopyCaptureManagerV1 = "ext_image_copy_capture_manager_v1";

    public const string ExtOutputImageCaptureSourceManagerV1 = "ext_output_image_capture_source_manager_v1";

    public const string ZwlrScreencopyManagerV1 = "zwlr_screencopy_manager_v1";

    public const string ZwpPointerGesturesV1 = "zwp_pointer_gestures_v1";

    public const string ZwpTabletManagerV2 = "zwp_tablet_manager_v2";

    public const string ZwlrVirtualPointerManagerV1 = "zwlr_virtual_pointer_manager_v1";

    public const string OrgKdeKwinFakeInput = "org_kde_kwin_fake_input";
}
