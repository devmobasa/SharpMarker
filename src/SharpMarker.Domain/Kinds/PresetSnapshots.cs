namespace SharpMarker.Domain.Kinds;

/// <summary>Captures drawing defaults or the selected shape's supported style and kind-specific options.</summary>
public static class PresetSnapshots
{
    public static PresetSlot Capture( ToolSettings tools, Shape? shape )
    {
        var tool = shape is null ? tools.CurrentTool : ShapeTool( shape );
        var text = shape is TextShape typed ? typed.TextStyle : tools.Text;
        var note = shape is TextShape typedNote && StickyNotes.IsNote( typedNote );

        return new( tool, shape?.Style ?? tools.StyleFor( tool ), text )
        {
            SmoothingPasses = tools.SmoothingPasses,
            Arrow = tool == Tool.Arrow ? CaptureArrow( shape, tools.Arrow ) : null,
            Polygon = tool == Tool.Polygon ? (shape as PolygonShape)?.Generator ?? tools.Polygon : null,
            Redaction = tool == Tool.Redaction ? CaptureRedaction( shape, tools.Redaction ) : null,
            StampGlyph = (shape as StampShape)?.Glyph ?? tools.StampGlyph,
            StampSize = (shape as StampShape)?.Size ?? tools.StampSize,
            StickyNote = note,
            NoteColor = note ? text.Background : null
        };
    }

    private static ArrowDefaults CaptureArrow( Shape? shape, ArrowDefaults defaults )
    {
        if ( shape is ArrowShape arrow )
        {
            return new( arrow.ArrowStyle, arrow.Heads, arrow.Label is not null, arrow.Bend, arrow.HeadLength, arrow.HeadAngle );
        }

        return defaults;
    }

    private static RedactionDefaults CaptureRedaction( Shape? shape, RedactionDefaults defaults )
    {
        if ( shape is RedactionShape redaction )
        {
            return new( redaction.Mode, redaction.Area.Kind, redaction.Strength );
        }

        return defaults;
    }

    private static Tool ShapeTool( Shape shape ) => shape switch
    {
        StrokeShape { Kind: StrokeKind.Highlighter } => Tool.Highlighter,
        StrokeShape => Tool.Pen,
        LineShape => Tool.Line,
        ArrowShape => Tool.Arrow,
        RectangleShape => Tool.Rectangle,
        EllipseShape => Tool.Ellipse,
        PolygonShape => Tool.Polygon,
        StampShape => Tool.Stamp,
        CalloutShape => Tool.Callout,
        TextShape => Tool.Text,
        ImageShape => Tool.Image,
        RedactionShape => Tool.Redaction,
        _ => Tool.Select
    };
}
