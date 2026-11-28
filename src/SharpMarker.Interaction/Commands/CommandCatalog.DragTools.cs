using SharpMarker.Config;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Localization;

namespace SharpMarker.Interaction.Commands;

public sealed partial class CommandCatalog
{
    private static readonly DrawingConfig DefaultDrawing = new( );

    private HashSet<CommandId> FindDragCommands( DrawingConfig drawing, DragShortcutText text ) =>
    [
        .. _commands
            .Where( command => !ToolDragShortcuts.ForCommand( drawing, command.Id, text ).IsEmpty )
            .Select( command => command.Id )
    ];

    private static CommandDef WithDragMapping( CommandDef command, DrawingConfig drawing, DragText text )
    {
        if ( command.Name == CommandNames.RadialMenuClick )
        {
            return WithMiddleBindings( command, drawing.DragTools.Middle );
        }

        var modifier = command.Name switch
        {
            CommandNames.DrawFreehand => DragModifier.None,
            CommandNames.DrawLine => DragModifier.Shift,
            CommandNames.DrawRectangle => DragModifier.Ctrl,
            CommandNames.DrawArrow => DragModifier.CtrlShift,
            CommandNames.DrawEllipse => DragModifier.Tab,
            _ => ( DragModifier? ) null
        };

        if ( modifier is not { } slot )
        {
            return command;
        }

        var left = drawing.LeftDragBinding( slot );
        var right = drawing.DragTools.Right.Binding( slot );
        var middle = drawing.DragTools.Middle.Binding( slot );
        if ( left == DefaultDrawing.LeftDragBinding( slot ) && right.Tool == DragTool.Default && middle.Tool == DragTool.Default )
        {
            return command;
        }

        var label = text.Left( left, slot == DragModifier.None );
        label = text.Right( label, right );
        label = text.Middle( label, middle );

        return command with { Label = label };
    }

    private static CommandDef WithMiddleBindings( CommandDef command, DragButtonConfig middle )
    {
        var defaults = Enum.GetValues<DragModifier>( )
            .Where( modifier => middle.Binding( modifier ).Tool == DragTool.Default )
            .ToArray( );
        if ( defaults.Length == Enum.GetValues<DragModifier>( ).Length )
        {
            return command;
        }

        var bindings = defaults.Select( modifier => modifier switch
        {
            DragModifier.Shift => "Shift+Middle",
            DragModifier.Ctrl => "Ctrl+Middle",
            DragModifier.CtrlShift => "Ctrl+Shift+Middle",
            DragModifier.Tab => "Tab+Middle",
            _ => "Middle click"
        } );

        return command with { HelpBindingOverride = defaults.Length == 0 ? null : string.Join( " / ", bindings ) };
    }

}
