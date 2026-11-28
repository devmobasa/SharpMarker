using System.Collections.Immutable;

namespace SharpMarker.Config;

/// <summary>The effective drag mappings shared by Settings and the overlay. Button colours stay local to their gesture.</summary>
public static class DragShortcutBindings
{
    public static DragTool? ToolFor( CommandId command ) => command.Value switch
    {
        CommandIds.ToolSelect => DragTool.Select,
        CommandIds.ToolPen => DragTool.Pen,
        CommandIds.ToolShapePen => DragTool.ShapePen,
        CommandIds.ToolHighlighter => DragTool.Highlighter,
        CommandIds.ToolLine => DragTool.Line,
        CommandIds.ToolArrow => DragTool.Arrow,
        CommandIds.ToolRectangle => DragTool.Rectangle,
        CommandIds.ToolEllipse => DragTool.Ellipse,
        CommandIds.ToolPolygon => DragTool.Polygon,
        CommandIds.ToolStamp => DragTool.Stamp,
        CommandIds.ToolCallout => DragTool.Callout,
        CommandIds.ToolEraser => DragTool.Eraser,
        CommandIds.ToolRedaction => DragTool.Redaction,
        _ => null
    };

    public static ImmutableArray<DragShortcutBinding> ForTool( DrawingConfig drawing, DragTool tool )
    {
        var bindings = ImmutableArray.CreateBuilder<DragShortcutBinding>( );
        foreach ( var modifier in Enum.GetValues<DragModifier>( ) )
        {
            Add( bindings, DragSettingNames.Left, modifier, drawing.LeftDragBinding( modifier ), tool );
            Add( bindings, DragSettingNames.Right, modifier, drawing.DragTools.Right.Binding( modifier ), tool );
            Add( bindings, DragSettingNames.Middle, modifier, drawing.DragTools.Middle.Binding( modifier ), tool );
        }

        return bindings.ToImmutable( );
    }

    private static void Add( ImmutableArray<DragShortcutBinding>.Builder bindings, string button, DragModifier modifier, DragBinding binding, DragTool tool )
    {
        if ( binding.Tool == tool )
        {
            bindings.Add( new( button, modifier, binding.Color ) );
        }
    }

    /// <summary>Chooses one left modifier for this tool. None clears its modifier drags, preserving button mappings and colours.</summary>
    public static DrawingConfig Choose( DrawingConfig drawing, DragTool tool, DragModifier modifier )
    {
        foreach ( var slot in Enum.GetValues<DragModifier>( ) )
        {
            if ( slot != DragModifier.None && drawing.LeftDragBinding( slot ).Tool == tool )
            {
                drawing = SetLeft( drawing, slot, DragTool.Pen );
            }
        }

        return modifier == DragModifier.None ? drawing : SetLeft( drawing, modifier, tool );
    }

    private static DrawingConfig SetLeft( DrawingConfig drawing, DragModifier modifier, DragTool tool )
    {
        var left = drawing.DragTools.Left;
        left = modifier switch
        {
            DragModifier.Shift => left with { ShiftDragTool = tool },
            DragModifier.Ctrl => left with { CtrlDragTool = tool },
            DragModifier.CtrlShift => left with { CtrlShiftDragTool = tool },
            DragModifier.Tab => left with { TabDragTool = tool },
            _ => left
        };

        return drawing with { DragTools = drawing.DragTools with { Left = left } };
    }
}

public sealed record DragShortcutBinding( string Button, DragModifier Modifier, string? Color );
