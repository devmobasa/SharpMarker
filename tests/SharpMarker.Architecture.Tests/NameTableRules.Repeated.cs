namespace SharpMarker.Architecture.Tests;

internal static partial class NameTableRules
{
    /// <summary>
    /// Values that several projects' <c>Names</c> tables declare because each means something else there, with the projects in ordinal
    /// order. Settings is the Configurator project. Config and Domain share no project, and Settings may not reference Interaction.
    /// </summary>
    internal static readonly RepeatedValue[] Repeated =
    [
        new( "+", ["Config", "Interaction", "Services"], "a key name in bindings; the step section's add button label; tesseract's language separator" ),
        new( "--about", ["App", "Config"],
            "the wayscriber command line's --about option; the Settings app's About argument, which Config names for the Mac host" ),
        new( "C", ["Config", "Interaction"], "a key name in bindings; the replay bar's Cut key as its key list shows it" ),
        new( "D", ["Config", "Services"], "a key name in bindings; the hyphenated Guid format" ),
        new( "Sans", ["Config", "Domain"], "the default drawing font in settings; the family of drawn and chrome text, which Config cannot reach" ),
        new( "Space", ["Config", "Interaction"], "a key name in bindings; the replay bar's Play key as its key list shows it" ),
        new( "[", ["Config", "Interaction"], "a key name in bindings; the replay bar's range start key as its key list shows it" ),
        new( "]", ["Config", "Interaction"], "a key name in bindings; the replay bar's range end key as its key list shows it" ),
        new( "_", ["Config", "Configurator"], "a key name in bindings; the separator in Settings' automation names" ),
        new( "active", ["Config", "Services"], "the render profiles' active key in settings; systemd's active unit state" ),
        new( "arrowStyle", ["Configurator", "Domain"], "Settings' key for the default arrow style; the arrow's property" ),
        new( "background", ["Configurator", "Domain", "Interaction"],
            "Settings' background service section; the note's background property; the board menu pane, which Interaction's command layer " +
            "also reads as the note's property" ),
        new( "black", ["App", "Config"], "a --mode word for the blackboard; a named colour in settings" ),
        new( "blue", ["Config", "Domain"], "a named colour in settings; a sticky note colour" ),
        new( "color", ["Configurator", "Interaction"], "a board template field in Settings; a style command's word" ),
        new( "contrast", ["Configurator", "Interaction"], "the pen contrast switch of a Settings board template; the board editor's segment" ),
        new( "default", ["Config", "Interaction"], "a drag tool's default action in settings; the default capture delivery, also a --mode word" ),
        new( "drawing", ["Config", "Configurator"], "the drawing settings section; Settings' sidebar group of that name" ),
        new( "enabled", ["Configurator", "Services"], "the switch heading a Settings section; systemd's enabled unit file state" ),
        new( "eraser", ["Configurator", "Interaction"], "Settings' eraser group; the properties panel's eraser section" ),
        new( "eraser_mode_object", ["Config", "Interaction"], "the command; the properties panel segment that runs it, named after it" ),
        new( "eraser_mode_pixel", ["Config", "Interaction"], "the command; the properties panel segment that runs it, named after it" ),
        new( "eraser_shape_rectangle", ["Config", "Interaction"], "the command; the properties panel segment that runs it, named after it" ),
        new( "eraser_shape_round", ["Config", "Interaction"], "the command; the properties panel segment that runs it, named after it" ),
        new( "fill", ["Domain", "Interaction"],
            "the fill property; the toolbar's Fill checkbox, and TokenNames.Fill, which only Interaction's command layer reads, as the property and " +
            "as a style command's word" ),
        new( "gestures", ["Config", "Configurator"], "the persisted touch switch; the independent Drawing drag-tools card identity" ),
        new( "green", ["Config", "Domain"], "a named colour in settings; a sticky note colour" ),
        new( "help", ["Configurator", "Interaction"], "Settings' help overlay group; the help overlay surface" ),
        new( "history", ["Configurator", "Interaction"], "Settings' history tab and group; the toolbar popup's history pane" ),
        new( "kind", ["Interaction", "Services"], "the properties panel's kind section; the kind key in stored sessions" ),
        new( "menu", ["Configurator", "Interaction"], "a board card's menu button in Settings; the context menu surface" ),
        new( "monitors", ["Configurator", "Interaction"], "Settings' monitors group; the capture area of every monitor" ),
        new( "move", ["Configurator", "Interaction"], "a saved session's Move button in Settings; the toolbar's move action and cursor" ),
        new( "name", ["Config", "Configurator", "Interaction"],
            "a JSON field of hyprctl and of the PNG picker reply; Settings' name fields; the board editor's name field" ),
        new( "opacity", ["Domain", "Interaction"], "the opacity property; TokenNames.Opacity, a style command's word in Interaction's command layer" ),
        new( "orange", ["Config", "Domain"], "a named colour in settings; a sticky note colour" ),
        new( "overlay", ["Config", "Configurator", "Interaction"], "the overlay settings section; Settings' sidebar group; a board editor caption" ),
        new( "palette", ["Configurator", "Interaction"], "Settings' palette tab; the command palette surface and the toolbar popup pane" ),
        new( "pdf", ["Configurator", "Services"], "the PDF settings section; the extension of a saved PDF" ),
        new( "persist", ["Configurator", "Interaction"], "a board template switch in Settings; the board editor's checkbox" ),
        new( "pinned", ["Configurator", "Interaction"], "a board template switch in Settings; the board editor's checkbox" ),
        new( "purple", ["Config", "Domain"], "a named colour in settings; a sticky note colour" ),
        new( "region", ["Configurator", "Interaction"], "Settings' region picker group; the capture area of a chosen region" ),
        new( "rotation", ["Domain", "Interaction"], "the rotation property; TokenNames.Rotation, a style command's word in Interaction's command layer" ),
        new( "row", ["Configurator", "Interaction"], "a preset row's automation name in Settings; the toolbar grid's row action" ),
        new( "s", ["Interaction", "Services"], "the south resize handle and the seconds unit; the D-Bus string signature" ),
        new( "save", ["Configurator", "Interaction"], "Settings' Save button and autosave group; the toolbar's Save toggle" ),
        new( "sessions", ["Config", "Interaction"], "the sessions folder; the sessions panel" ),
        new( "shapes", ["Configurator", "Interaction"], "Settings' shapes tab and group; the toolbar's shapes menu" ),
        new( "wayscriber", ["Config", "Platform.Wayland"],
            "a folder name that counts as Wayscriber's own; the Wayland app id, which Platform may not take from Config" ),
        new( "spacing", ["Configurator", "Interaction"], "a board template field in Settings; the board editor's spacing slider" ),
        new( "start", ["Configurator", "Domain"], "the start chip on a Settings board card; a line's start handle" ),
        new( "stroke", ["Domain", "Interaction"],
            "the stroke kind and property; the toolbar's colour button, and TokenNames.Stroke, a copy of the property that only " +
            "Interaction's command layer reads" ),
        new( "text", ["Configurator", "Domain", "Interaction"],
            "Settings' text group; the text kind and property; the text editor surface, and TokenNames.Text, a copy of the property that only " +
            "Interaction's command layer reads" ),
        new( "textHalo", ["Configurator", "Domain"], "the Settings control identity; the whole-box text property, which Settings cannot reference" ),
        new( "toolbar", ["Configurator", "Interaction"], "the toolbar settings section; the toolbar surface" ),
        new( "transparent", ["App", "Services"], "a --mode word for the transparent board; the transparent board's kind in stored sessions" ),
        new( "white", ["App", "Config"], "a --mode word for the whiteboard; a named colour in settings" ),
        new( "width", ["Domain", "Interaction"], "the width property; the width slider's widget id" ),
        new( "yellow", ["Config", "Domain"], "a named colour in settings; a sticky note colour" ),
        new( "zoom", ["Configurator", "Interaction"], "Settings' zoom pill tab and group; the context menu's zoom pane" )
    ];
}
