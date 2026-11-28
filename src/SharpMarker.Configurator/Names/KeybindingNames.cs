using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator;

/// <summary>Control names on the Keybindings page. Names that belong to a command end with the command's ID suffix.</summary>
internal static class KeybindingNames
{
    internal const string Row = "row_";

    internal const string Chip = "chip_";

    internal const string RemoveChip = "chipx_";

    internal const string Add = "add_";

    internal const string Reset = "reset_";

    internal const string EditText = "edit_";

    internal const string Keep = "keep_";

    internal const string Modified = "modified_";

    internal const string Conflict = "conflict_";

    internal const string Invalid = "invalid_";

    internal const string Unbound = "unbound_";

    internal const string Default = "default_";

    internal const string Detail = "detail_";

    internal const string Recorder = "recorder_";

    internal const string RecorderText = "recorder_text_";

    internal const string RecorderError = "recorder_error_";

    internal const string RecorderHint = "recorder_hint_";

    internal const string ConflictPanel = "conflict_panel_";

    internal const string ConflictReplace = "conflict_replace_";

    internal const string ConflictSwap = "conflict_swap_";

    internal const string ConflictCancel = "conflict_cancel_";

    internal const string ConflictShow = "conflict_show_";

    internal const string TextEditor = "text_";

    internal const string TextApply = "text_apply_";

    internal const string TextCancel = "text_cancel_";

    internal const string TextError = "text_error_";

    internal const string Remove = "remove_";

    internal const string Search = "binding_search";

    internal const string SearchEmpty = "binding_search_empty";

    internal const string Find = "binding_find";

    internal const string FindPrompt = "binding_find_prompt";

    internal const string FindToken = "binding_find_token";

    internal const string FindClear = "binding_find_clear";

    internal const string FilterPrefix = "filter_";

    internal const string Section = global::SharpMarker.Config.ConfiguratorSections.Keybindings;

    internal const string CategoryPrefix = "category_";

    internal const string ResetShown = "binding_reset_shown";

    internal const string ResetAll = "binding_reset_all";

    internal const string ResetQuestion = "binding_reset_question";

    internal const string ResetConfirm = "binding_reset_confirm";

    internal const string ResetCancel = "binding_reset_cancel";

    internal const string Hyprland = "hyprland_";

    internal const string HyprlandWarning = "hyprland_warning_";

    internal const string HyprlandKeep = "hyprland_keep_";

    internal const string HyprlandCancel = "hyprland_cancel_";

    internal const string HyprlandFind = "binding_hyprland_find";

    internal const string HyprlandRefresh = "binding_hyprland_refresh";

    internal const string HyprlandStatus = "binding_hyprland_status";

    internal const string TakenByHyprlandFilter = "hyprland";

    /// <summary>The part of a control's name that identifies the command: its ID with separators written as underscores.</summary>
    internal static string Suffix( CommandId id ) => NameParts.Underscored( id.Value );

    /// <summary>The name of a control that belongs to a command, from the prefix of its kind and the command.</summary>
    internal static string Of( string prefix, CommandId id ) => OfSuffix( prefix, Suffix( id ) );

    /// <summary>The name of a control that belongs to a command, from the prefix of its kind and the command's ID as the commands list it.</summary>
    internal static string Of( string prefix, string commandId ) => Of( prefix, new CommandId( commandId ) );

    /// <summary>The name of the nth chip or remove button of a command, from the prefix of its kind and the command's ID.</summary>
    internal static string Of( string prefix, string commandId, int index ) => NameParts.Numbered( Of( prefix, commandId ), index );

    /// <summary>The name of a control that belongs to a command, from the prefix of its kind and the command's suffix.</summary>
    internal static string OfSuffix( string prefix, string suffix ) => prefix + suffix;

    /// <summary>The name of the nth chip or remove button of a command, from the prefix of its kind and the command's suffix.</summary>
    internal static string OfSuffix( string prefix, string suffix, int index ) => NameParts.Numbered( OfSuffix( prefix, suffix ), index );

    /// <summary>The name of a filter button, from its identity.</summary>
    internal static string Filter( KeybindingFilter filter ) => FilterPrefix + (filter switch
    {
        KeybindingFilter.All => "all",
        KeybindingFilter.Modified => "modified",
        KeybindingFilter.Conflicts => "conflicts",
        KeybindingFilter.Unbound => "unbound",
        KeybindingFilter.TakenByHyprland => TakenByHyprlandFilter,
        _ => throw new ArgumentOutOfRangeException( nameof( filter ) )
    });

    /// <summary>The name of a category button, from its stable category id.</summary>
    internal static string Category( CommandCategoryId id ) => CategoryPrefix + CommandGroups.Key( id );
}
