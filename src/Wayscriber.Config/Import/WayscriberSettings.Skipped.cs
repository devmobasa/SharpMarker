namespace Wayscriber.Config;

public static partial class WayscriberSettings
{
    private static readonly HashSet<string> Skipped = new( StringComparer.Ordinal )
    {
        "keybindings.open_context_menu",
        "ui.help_overlay_context_filter", "config_revision", "ui.xdg_fullscreen",
        "tray.icon_style", "drawing.hit_test_linear_threshold", "drawing.quick_colors", "drawing.share_tool_color", "boards.items",
        "boards.persist_customizations", "boards.show_board_badge", "session.persist_transparent", "session.persist_whiteboard",
        "session.persist_blackboard", "session.storage", "session.custom_directory", "session.per_output", "ui.toolbar.backend",
        "ui.toolbar.show_more_colors", "ui.toolbar.show_actions_advanced", "ui.toolbar.show_zoom_actions", "ui.toolbar.zoom_chip_display",
        "ui.toolbar.show_pages_section", "ui.toolbar.show_boards_section", "ui.toolbar.show_text_controls",
        "ui.toolbar.show_marker_opacity_section", "ui.toolbar.context_aware_ui", "ui.toolbar.top_offset", "ui.toolbar.top_offset_y",
        "ui.toolbar.force_inline", "ui.toolbar.rebind_modifier", "ui.radial_menu_mouse_binding", "ui.keep_light_overlays_on_all_outputs",
        "ui.show_capabilities_warning", "ui.input_hud.mode", "ui.click_highlight.show_on_highlight_tool",
        "ui.click_highlight.force_in_light_mode", "ui.help_overlay_style.font_family", "capture.region.picker",
        "history.redo_all_delay_ms", "history.custom_undo_delay_ms", "history.custom_redo_delay_ms", "performance.buffer_count",
        "performance.enable_vsync", "performance.max_fps_no_vsync", "performance.ui_animation_fps", "tablet.min_thickness",
        "tablet.max_thickness", "tablet.pressure_variation_threshold", "tablet.pressure_thickness_edit_mode",
        "tablet.pressure_thickness_entry_mode", "tablet.pressure_thickness_scale_step", "tablet.stylus_button.action",
        "tablet.stylus_button2.action"
    };
}
