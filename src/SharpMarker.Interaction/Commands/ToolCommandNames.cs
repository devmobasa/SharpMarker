using System.Collections.Frozen;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// The commands that choose a tool, both ways round: the one table the commands run from and the toolbar, menus and palette tick their
/// buttons and rows by, so a command or tool renamed in one place cannot untick in another.
/// </summary>
internal static class ToolCommandNames
{
    private static readonly (string Name, Tool Tool)[] Pairs =
    [
        (CommandNames.EnterPenMode, Tool.Pen),
        (CommandNames.ToggleShapePen, Tool.ShapePen),
        (CommandNames.EnterLineMode, Tool.Line),
        (CommandNames.EnterRectangleMode, Tool.Rectangle),
        (CommandNames.EnterEllipseMode, Tool.Ellipse),
        (CommandNames.EnterArrowMode, Tool.Arrow),
        (CommandNames.EnterSelectMode, Tool.Select),
        (CommandNames.EnterTextMode, Tool.Text),
        (CommandNames.EnterStampMode, Tool.Stamp),
        (CommandNames.EnterCalloutMode, Tool.Callout),
        (CommandNames.EnterHighlighterMode, Tool.Highlighter),
        (CommandNames.EnterObjectEraserMode, Tool.Eraser),
        (CommandNames.EnterRedactionMode, Tool.Redaction)
    ];

    /// <summary>The tool each command chooses.</summary>
    internal static FrozenDictionary<string, Tool> Tools { get; } = Pairs.ToFrozenDictionary( pair => pair.Name, pair => pair.Tool, StringComparer.Ordinal );

    private static readonly FrozenDictionary<Tool, string> Names = Pairs.ToFrozenDictionary( pair => pair.Tool, pair => pair.Name );

    /// <summary>The command that chooses <paramref name="tool"/>, or none for a tool no single command chooses, such as the polygons.</summary>
    internal static string? NameOf( Tool tool ) => Names.GetValueOrDefault( tool );
}
