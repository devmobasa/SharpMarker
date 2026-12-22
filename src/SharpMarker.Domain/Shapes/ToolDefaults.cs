using System.Collections.Immutable;

namespace SharpMarker.Domain;

/// <summary>
/// What a style edit does to the settings of the next drawing. The toolbar, the pickers, the palette, the shortcuts and the wheel all ask
/// here, and so do their previews. The drawing tools share their colour, opacity and width. The highlighter has its own: an edit made
/// while it is the tool changes only it, and an edit made with another tool leaves its colour and opacity. Only a new width of the pen
/// gives it a new width too.
/// </summary>
public static class ToolDefaults
{
    private const float MinimumHighlighterWidth = 16;

    private const float HighlighterWidthPerPenWidth = 2.5f;

    private const float MinimumFontSize = 8;

    private const float MaximumFontSize = 200;

    private const float MinimumPolygonSides = 3;

    private const float MaximumPolygonSides = 12;

    /// <summary>
    /// The tools after one property is set while <paramref name="current"/> is the tool, or null when the property is none of theirs or the
    /// value does not suit it.
    /// </summary>
    public static ToolSettings? WithProperty( ToolSettings tools, string id, PropertyValue value, Tool current ) => id switch
    {
        DrawingPropertyNames.RedactionMode or DrawingPropertyNames.RedactionArea or DrawingPropertyNames.Strength => WithRedaction( tools, id, value ),
        DrawingPropertyNames.ArrowStyle or DrawingPropertyNames.Heads or DrawingPropertyNames.Bend or DrawingPropertyNames.HeadLength
            or DrawingPropertyNames.HeadAngle => WithArrow( tools, id, value ),
        DrawingPropertyNames.Sides => WithPolygonSides( tools, value ),
        DrawingPropertyNames.FontSize or DrawingPropertyNames.FontFamily or DrawingPropertyNames.FontWeight or DrawingPropertyNames.FontItalic
            or DrawingPropertyNames.TextHalo => WithText( tools, id, value ),
        _ => WithStyles( tools, id, value, current )
    };

    /// <summary>
    /// The tools given the pen colour a board asks for. The board chooses it for the pen, so the highlighter keeps its own even while it is
    /// the tool.
    /// </summary>
    public static ToolSettings WithBoardPen( ToolSettings tools, Rgba color ) =>
        WithStyles( tools, DrawingPropertyNames.Stroke, new PropertyValue.Color( color ), Tool.Pen ) ?? tools;

    /// <summary>
    /// The tools a named preset gives. As with every style edit, one chosen while the highlighter is the tool changes only the highlighter,
    /// which keeps the preset's width even beyond the thickness range, as a preset slot does.
    /// </summary>
    public static ToolSettings WithPreset( ToolSettings tools, Style style, TextStyle text )
    {
        if ( tools.CurrentTool == Tool.Highlighter )
        {
            return tools.WithStyles( tools.Styles.SetItem( Tool.Highlighter, style ) );
        }

        var drawing = style with { Width = Math.Clamp( style.Width, tools.MinThickness, tools.MaxThickness ) };
        var styles = tools.Styles.ToImmutableDictionary( pair => pair.Key, pair => pair.Key switch
        {
            Tool.Highlighter => HighlighterBeside( tools, drawing.Width ),
            Tool.Eraser => pair.Value,
            _ => drawing
        } );

        return tools.WithDrawingSettings( styles, text, tools.MinThickness, tools.MaxThickness, tools.SmoothingPasses );
    }

    /// <summary>
    /// The highlighter after an edit made with another tool that leaves the pen at <paramref name="penWidth"/>: its own colour and opacity, and
    /// wider than the pen. It keeps a width of its own until the pen's changes.
    /// </summary>
    private static Style HighlighterBeside( ToolSettings before, float penWidth )
    {
        var highlighter = before.Styles[Tool.Highlighter];
        if ( penWidth == before.Styles[Tool.Pen].Width )
        {
            return highlighter;
        }

        return highlighter with { Width = HighlighterWidth( penWidth ) };
    }

    /// <summary>The highlighter's width beside a pen of <paramref name="penWidth"/>, which may exceed the thickness range.</summary>
    internal static float HighlighterWidth( float penWidth ) => MathF.Max( MinimumHighlighterWidth, HighlighterWidthPerPenWidth * penWidth );

    private static ToolSettings? WithRedaction( ToolSettings tools, string id, PropertyValue value )
    {
        var redaction = tools.Redaction.WithProperty( id, value );

        return redaction is null ? null : tools with { Redaction = redaction };
    }

    private static ToolSettings? WithArrow( ToolSettings tools, string id, PropertyValue value )
    {
        var arrow = tools.Arrow.WithProperty( id, value );

        return arrow is null ? null : tools with { Arrow = arrow };
    }

    private static ToolSettings? WithPolygonSides( ToolSettings tools, PropertyValue value )
    {
        if ( value is not PropertyValue.Number { Value: >= MinimumPolygonSides and <= MaximumPolygonSides } sides )
        {
            return null;
        }

        return tools with { Polygon = tools.Polygon with { Sides = ( int ) MathF.Round( sides.Value ) } };
    }

    private static ToolSettings? WithText( ToolSettings tools, string id, PropertyValue value )
    {
        var text = (id, value) switch
        {
            (DrawingPropertyNames.FontSize, PropertyValue.Number size ) when float.IsFinite( size.Value ) =>
                tools.Text with { Size = Math.Clamp( size.Value, MinimumFontSize, MaximumFontSize ) },
            (DrawingPropertyNames.FontFamily, PropertyValue.Text family ) when !string.IsNullOrWhiteSpace( family.Value ) =>
                tools.Text with { Family = family.Value },
            _ => TextFormatting.WithProperty( tools.Text, id, value )
        };

        return text is null ? null : tools with { Text = text };
    }

    private static ToolSettings? WithStyles( ToolSettings tools, string id, PropertyValue value, Tool current )
    {
        if ( !IsStyleValue( id, value ) )
        {
            return null;
        }

        var styles = tools.Styles.ToBuilder( );
        if ( current == Tool.Highlighter && id != DrawingPropertyNames.Fill )
        {
            styles[Tool.Highlighter] = Edited( tools, Tool.Highlighter, styles[Tool.Highlighter], id, value );

            return tools.WithStyles( styles.ToImmutable( ) );
        }

        foreach ( var (tool, style) in tools.Styles )
        {
            if ( tool != Tool.Highlighter && (id != DrawingPropertyNames.Width || SharesWidth( tool, current )) )
            {
                styles[tool] = Edited( tools, tool, style, id, value );
            }
        }

        styles[Tool.Highlighter] = HighlighterBeside( tools, styles[Tool.Pen].Width );
        var edited = tools.WithStyles( styles.ToImmutable( ) );

        return id == DrawingPropertyNames.Fill && value is PropertyValue.Color { Value: { } fill } ? edited with { LastFill = fill } : edited;
    }

    private static bool IsStyleValue( string id, PropertyValue value ) => (id, value) switch
    {
        (DrawingPropertyNames.Stroke, PropertyValue.Color { Value: not null } ) => true,
        (DrawingPropertyNames.Fill, PropertyValue.Color ) => true,
        (DrawingPropertyNames.Width or DrawingPropertyNames.Opacity, PropertyValue.Number number ) => float.IsFinite( number.Value ),
        _ => false
    };

    /// <summary>Whether a width edit reaches a tool: with the eraser only the eraser, with another tool every tool except the eraser.</summary>
    private static bool SharesWidth( Tool tool, Tool current ) => (tool == Tool.Eraser) == (current == Tool.Eraser);

    private static Style Edited( ToolSettings tools, Tool tool, Style style, string id, PropertyValue value ) => (id, value) switch
    {
        (DrawingPropertyNames.Stroke, PropertyValue.Color { Value: { } color } ) => CalloutColor.Recolored( tool, style, color ),
        (DrawingPropertyNames.Fill, PropertyValue.Color fill ) => style with { Fill = fill.Value },
        (DrawingPropertyNames.Width, PropertyValue.Number width ) => style with
        {
            Width = Math.Clamp( width.Value, tools.MinThickness, MaximumWidth( tools, tool, style ) )
        },
        (DrawingPropertyNames.Opacity, PropertyValue.Number opacity ) => style with { Opacity = Math.Clamp( opacity.Value, 0, 1 ) },
        _ => style
    };

    /// <summary>A highlighter that its pen made wider than the thickness range is not cut to the range by a step up.</summary>
    private static float MaximumWidth( ToolSettings tools, Tool tool, Style style ) =>
        tool == Tool.Highlighter ? MathF.Max( tools.MaxThickness, style.Width ) : tools.MaxThickness;
}
