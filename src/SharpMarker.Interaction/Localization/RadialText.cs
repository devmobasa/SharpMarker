using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Localization;

/// <summary>The radial menu's slices and the tools they open: the key list each language names the slices by.</summary>
internal enum RadialItem
{
    Pen, Highlighter, Shapes, Line, Rectangle, Ellipse, Polygon, ShapePen, Redaction, Arrow, Select, Notes, Callout, StickyNote, Text, Eraser
}

public abstract class RadialText
{
    /// <summary>The ring in order: each slice's icon and command, or the tools a slice opens.</summary>
    private static readonly Entry[] Layout =
    [
        Tool( RadialItem.Pen, CommandIds.ToolPen, CommandNames.EnterPenMode ),
        Tool( RadialItem.Highlighter, CommandIds.ToolHighlighter, CommandNames.EnterHighlighterMode ),
        new( RadialItem.Shapes, ProtocolNames.ToolsShapes, null,
        [
            Tool( RadialItem.Line, CommandIds.ToolLine, CommandNames.EnterLineMode ),
            Tool( RadialItem.Rectangle, CommandIds.ToolRectangle, CommandNames.EnterRectangleMode ),
            Tool( RadialItem.Ellipse, CommandIds.ToolEllipse, CommandNames.EnterEllipseMode ),
            Tool( RadialItem.Polygon, CommandIds.ToolPolygon, CommandNames.EnterPolygonMode ),
            Tool( RadialItem.ShapePen, CommandIds.ToolShapePen, CommandNames.ToggleShapePen ),
            Tool( RadialItem.Redaction, CommandIds.ToolRedaction, CommandNames.EnterRedactionMode )
        ] ),
        Tool( RadialItem.Arrow, CommandIds.ToolArrow, CommandNames.EnterArrowMode ),
        Tool( RadialItem.Select, CommandIds.ToolSelect, CommandNames.EnterSelectMode ),
        new( RadialItem.Notes, CommandIds.ToolStickyNote, null,
        [
            Tool( RadialItem.Callout, CommandIds.ToolCallout, CommandNames.EnterCalloutMode ),
            Tool( RadialItem.StickyNote, CommandIds.ToolStickyNote, CommandNames.EnterStickyNoteMode )
        ] ),
        Tool( RadialItem.Text, CommandIds.ToolText, CommandNames.EnterTextMode ),
        Tool( RadialItem.Eraser, CommandIds.ToolEraser, CommandNames.EnterObjectEraserMode )
    ];

    /// <param name="transform">The language's construction-time transform, applied once to each label.</param>
    /// <param name="labels">The language's label for each <see cref="RadialItem"/>.</param>
    private protected RadialText( Func<string, string>? transform, IReadOnlyDictionary<RadialItem, string> labels )
    {
        transform ??= static value => value;
        Slices = [.. Layout.Select( entry => entry.Slice( labels, transform ) )];
    }

    public ImmutableArray<RadialSlice> Slices { get; }

    private static Entry Tool( RadialItem item, string icon, string command ) => new( item, icon, command, [] );

    /// <summary>A slice before its language names it.</summary>
    private sealed record Entry( RadialItem Item, string Icon, string? Command, Entry[] Children )
    {
        internal RadialSlice Slice( IReadOnlyDictionary<RadialItem, string> labels, Func<string, string> transform ) =>
            new( transform( labels[Item] ), Icon, Command, [.. Children.Select( child => child.Slice( labels, transform ) )] );
    }
}

public sealed class EnglishRadialText : RadialText
{
    private static readonly Dictionary<RadialItem, string> LabelCaptions = new( )
    {
        [RadialItem.Pen] = "Pen",
        [RadialItem.Highlighter] = "Highlighter",
        [RadialItem.Shapes] = "Shapes",
        [RadialItem.Line] = "Line",
        [RadialItem.Rectangle] = "Rectangle",
        [RadialItem.Ellipse] = "Ellipse",
        [RadialItem.Polygon] = "Polygon",
        [RadialItem.ShapePen] = "Shape Pen",
        [RadialItem.Redaction] = "Redaction",
        [RadialItem.Arrow] = "Arrow",
        [RadialItem.Select] = "Select",
        [RadialItem.Notes] = "Notes",
        [RadialItem.Callout] = "Callout",
        [RadialItem.StickyNote] = "Sticky note",
        [RadialItem.Text] = "Text",
        [RadialItem.Eraser] = "Eraser"
    };

    public EnglishRadialText( Func<string, string>? transform = null ) : base( transform, LabelCaptions )
    {
    }
}
