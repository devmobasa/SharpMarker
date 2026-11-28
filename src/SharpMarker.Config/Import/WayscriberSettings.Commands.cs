using System.Collections.Immutable;
using System.Text.Json.Nodes;

namespace SharpMarker.Config;

public static partial class WayscriberSettings
{
    private static readonly IReadOnlyDictionary<string, string> CommandAliases = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["select_selection_tool"] = CommandNames.EnterSelectMode,
        ["toggle_frozen_mode"] = "toggle_freeze",
        ["measure_mode"] = CommandNames.ToggleMeasure,
        ["toggle_click_highlight"] = CommandNames.ToggleClickHighlights,
        ["select_all"] = CommandNames.SelectAllObjects,
        ["board_1"] = CommandNames.SwitchBoard1,
        ["board_2"] = CommandNames.SwitchBoard2,
        ["board_3"] = CommandNames.SwitchBoard3,
        ["board_4"] = CommandNames.SwitchBoard4,
        ["board_5"] = CommandNames.SwitchBoard5,
        ["board_6"] = CommandNames.SwitchBoard6,
        ["board_7"] = CommandNames.SwitchBoard7,
        ["board_8"] = CommandNames.SwitchBoard8,
        ["board_9"] = CommandNames.SwitchBoard9,
        ["select_pen_tool"] = CommandNames.EnterPenMode,
        ["select_live_shape_tool"] = CommandNames.ToggleShapePen,
        ["select_marker_tool"] = CommandNames.EnterHighlighterMode,
        ["select_step_marker_tool"] = CommandNames.EnterCalloutMode,
        ["select_eraser_tool"] = CommandNames.EnterObjectEraserMode,
        ["select_spotlight_tool"] = CommandNames.ToggleSpotlight,
        ["select_laser_tool"] = CommandNames.ToggleLaserPointer,
        ["select_highlight_tool"] = CommandNames.ToggleHighlightPointer,
        ["toggle_highlight_tool"] = CommandNames.ToggleHighlightPointer,
        ["select_line_tool"] = CommandNames.EnterLineMode,
        ["select_rect_tool"] = CommandNames.EnterRectangleMode,
        ["select_ellipse_tool"] = CommandNames.EnterEllipseMode,
        ["select_triangle_tool"] = CommandNames.EnterTriangleMode,
        ["select_parallelogram_tool"] = CommandNames.EnterParallelogramMode,
        ["select_rhombus_tool"] = CommandNames.EnterRhombusMode,
        ["select_regular_polygon_tool"] = CommandNames.EnterPolygonMode,
        ["select_freeform_polygon_tool"] = CommandNames.EnterFreeformPolygonMode,
        ["select_arrow_tool"] = CommandNames.EnterArrowMode,
        ["select_blur_tool"] = CommandNames.EnterRedactionMode,
        ["reset_arrow_labels"] = "restart_arrow_labels",
        ["reset_step_markers"] = "restart_callout_numbers",
        ["duplicate_selection"] = CommandNames.DuplicateSelected,
        ["copy_selection"] = CommandNames.CopyShapes,
        ["paste_selection"] = CommandNames.PasteShapes,
        ["delete_selection"] = CommandNames.DeleteSelected,
        ["move_selection_to_front"] = CommandNames.BringSelectionToFront,
        ["move_selection_to_back"] = "send_selection_to_back",
        ["board_prev"] = CommandNames.PreviousBoard,
        ["board_next"] = CommandNames.NextBoard,
        ["board_new"] = CommandNames.NewBoard,
        ["board_duplicate"] = CommandNames.DuplicateBoard,
        ["board_delete"] = CommandNames.DeleteBoard,
        ["board_picker"] = "toggle_scene_list",
        ["board_paper_edit"] = CommandNames.EditBoard,
        ["page_prev"] = CommandNames.PreviousScene,
        ["page_next"] = CommandNames.NextScene,
        ["page_new"] = CommandNames.NewScene,
        ["page_duplicate"] = CommandNames.DuplicateScene,
        ["page_delete"] = CommandNames.DeleteScene,
        ["toggle_whiteboard"] = CommandNames.ToggleWhiteboard,
        ["toggle_blackboard"] = CommandNames.ToggleBlackboard,
        ["return_to_transparent"] = "return_to_transparent",
        ["toggle_light_mode"] = "toggle_passthrough",
        ["toggle_light_mode_drawing"] = CommandNames.PassthroughDrawToggle,
        ["toggle_selection_properties"] = CommandNames.OpenSelectionProperties,
        ["toggle_command_palette"] = CommandNames.OpenCommandPalette,
        ["export_canvas_file"] = "save_canvas_png",
        ["export_canvas_clipboard"] = CommandNames.CopyCanvasPng,
        ["export_canvas_clipboard_and_file"] = "copy_and_save_canvas_png",
        ["export_board_pdf_file"] = "save_board_pdf",
        ["export_all_boards_pdf_file"] = CommandNames.SaveAllScenesPdf,
        ["toggle_zoom_chip"] = CommandNames.ToggleZoomChip,
        ["toggle_radial_menu"] = "toggle_radial_menu"
    };

    private static string? BindingTarget( string name )
    {
        var mapped = CommandAliases.GetValueOrDefault( name, name );
        if ( CommandSpecifications.ByName.TryGetValue( mapped, out var command ) )
        {
            return KeybindingPrefix + command.Id.Value;
        }

        return null;
    }

    /// <summary>The first valid action replaces native bindings. Later actions for that command contribute only new chords.</summary>
    private static (AppConfig Config, JsonArray Contribution) MergeBinding( AppConfig current, AppConfig candidate, HashSet<CommandId> imported,
        string target )
    {
        var id = new CommandId( target[KeybindingPrefix.Length..] );
        var previous = imported.Add( id ) ? [] : current.Keybindings[id];
        var known = previous
            .Select( ChordOf )
            .ToHashSet( );

        var added = candidate.Keybindings[id]
            .Where( chord => known.Add( ChordOf( chord ) ) )
            .ToImmutableArray( );

        var bindings = candidate.Keybindings.SetItem( id, previous.AddRange( added ) );
        var contribution = new JsonArray( [.. added.Select( chord => ( JsonNode? ) JsonValue.Create( chord ) )] );

        return (candidate with { Keybindings = bindings }, contribution);
    }

    private static BindingChord ChordOf( string value )
    {
        KeybindingSyntax.TryParseProblem( value, out var parsed, out _ );

        return parsed.Chord;
    }
}
