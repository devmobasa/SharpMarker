using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

/// <summary>
/// The tool preview bubble beside the pointer: the current tool's icon, and a dot in its colour at its width. A tool without a colour of
/// its own, such as Select or the Eraser, shows a neutral dot.
/// </summary>
public sealed record ToolPreviewVisual( string Icon, Rgba Color, float DotDiameter, bool Neutral )
{
    /// <summary>The icon's side, as Wayscriber's 12 px glyph.</summary>
    public const float IconSize = 12;

    /// <summary>The space between the plate's edge and the icon or the dot.</summary>
    public const float Padding = 6;

    /// <summary>The space between the icon and the dot.</summary>
    public const float Gap = 4;
}

/// <summary>
/// Wayscriber's cursor tool preview (<c>show_tool_preview</c>), with its geometry: a 12 px icon and a dot of 3–14 px inside 6 px of
/// padding, 16 px below and right of the pointer and kept 4 px inside the output. It is chrome in the presentation layer, so a capture, an
/// export and a replay never hold it. The visual and its node are kept while nothing changes, so a frame of an idle pointer allocates
/// nothing for it.
/// </summary>
internal sealed class ToolPreview
{
    internal const float MinimumDot = 3;

    internal const float MaximumDot = 14;

    internal const float PointerOffset = 16;

    internal const float ViewportMargin = 4;

    private const string Owner = "tool-preview";

    private ToolPreviewVisual? _visual;

    private DisplayNode? _node;

    /// <summary>Adds the bubble for <paramref name="pointer"/>, or nothing for a tool it has no icon for, as the Laser or the Image tool.</summary>
    internal void Add( DisplayListBuilder builder, IToolPreviewContext app, Point2 pointer, Size2 viewport )
    {
        if ( Visual( app ) is not { } visual )
        {
            return;
        }

        var bounds = Bounds( visual.DotDiameter, pointer, viewport );
        _node = KeptNode( visual, bounds ) ?? new( new( NodeLayer.Presentation, Owner, 0 ), bounds, NodeSpace.Screen, visual );
        builder.Add( _node );
    }

    /// <summary>The bubble's place: after the pointer by the offset, and held inside the output by the margin.</summary>
    internal static Rect2 Bounds( float dotDiameter, Point2 pointer, Size2 viewport )
    {
        var width = ToolPreviewVisual.IconSize + ToolPreviewVisual.Gap + dotDiameter + ToolPreviewVisual.Padding * 2;
        var height = MathF.Max( ToolPreviewVisual.IconSize, dotDiameter ) + ToolPreviewVisual.Padding * 2;
        var left = Math.Clamp( pointer.X + PointerOffset, ViewportMargin, MathF.Max( ViewportMargin, viewport.Width - width - ViewportMargin ) );
        var top = Math.Clamp( pointer.Y + PointerOffset, ViewportMargin, MathF.Max( ViewportMargin, viewport.Height - height - ViewportMargin ) );

        return new( left, top, left + width, top + height );
    }

    /// <summary>The visual for the current tool, the one kept when the tool, its colour and its width are as they were.</summary>
    private ToolPreviewVisual? Visual( IToolPreviewContext app )
    {
        var tools = app.Session.Tools;
        var icon = Icon( tools.CurrentTool, app.StickyNoteArmed );
        if ( icon is null )
        {
            return null;
        }

        var neutral = tools.CurrentTool is Tool.Select or Tool.Eraser or Tool.Redaction;
        var color = app.StickyNoteArmed ? app.NextNoteColor : tools.StyleFor( tools.CurrentTool ).Stroke;
        var diameter = Math.Clamp( Width( tools ), MinimumDot, MaximumDot );
        if ( !IsVisualKept( icon, color, diameter, neutral ) )
        {
            _visual = new( icon, color, diameter, neutral );
        }

        return _visual;
    }

    /// <summary>The node of the last frame while it still shows this visual in this place, so a resting pointer's frame makes none.</summary>
    private DisplayNode? KeptNode( ToolPreviewVisual visual, Rect2 bounds ) => IsShowing( _node, visual, bounds ) ? _node : null;

    private static bool IsShowing( DisplayNode? node, ToolPreviewVisual visual, Rect2 bounds ) =>
        node is not null && ReferenceEquals( node.Payload, visual ) && node.Bounds == bounds;

    private bool IsVisualKept( string icon, Rgba color, float diameter, bool neutral ) =>
        _visual is { } kept && kept.Icon == icon && kept.Color == color && kept.DotDiameter == diameter && kept.Neutral == neutral;

    /// <summary>What the dot's width stands for: the text size for Text, otherwise the width the tool draws or erases with.</summary>
    private static float Width( ToolSettings tools ) => tools.CurrentTool == Tool.Text ? tools.Text.Size : tools.StyleFor( tools.CurrentTool ).Width;

    /// <summary>The toolbar's icon for the tool, or null for one the toolbar has no button for.</summary>
    internal static string? Icon( Tool tool, bool stickyNote ) => tool switch
    {
        Tool.Text when stickyNote => CommandIds.ToolStickyNote,
        Tool.Select => CommandIds.ToolSelect,
        Tool.Pen => CommandIds.ToolPen,
        Tool.ShapePen => CommandIds.ToolShapePen,
        Tool.Highlighter => CommandIds.ToolHighlighter,
        Tool.Line => CommandIds.ToolLine,
        Tool.Arrow => CommandIds.ToolArrow,
        Tool.Rectangle => CommandIds.ToolRectangle,
        Tool.Ellipse => CommandIds.ToolEllipse,
        Tool.Polygon => CommandIds.ToolPolygon,
        Tool.Stamp => CommandIds.ToolStamp,
        Tool.Callout => CommandIds.ToolCallout,
        Tool.Text => CommandIds.ToolText,
        Tool.Eraser => CommandIds.ToolEraser,
        Tool.Redaction => CommandIds.ToolRedaction,
        _ => null
    };
}
