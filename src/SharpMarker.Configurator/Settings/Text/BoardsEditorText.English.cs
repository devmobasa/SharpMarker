using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

public sealed partial class BoardsEditorText
{
    public static BoardsEditorText English { get; } = new( )
    {
        Templates = "Board templates",
        TemplatesHelp = "A template with a shipped board's ID, such as whiteboard, sets that board in a new session; any " +
                        "other is offered in New board › and can be a start board.",
        Name = "Name",
        NameHelp = "Shown in New board › and the boards panel.",
        Id = "ID",
        IdHelp = "Names the board for Start board and --mode.",
        Color = "Colour",
        ColorHelp = "Nothing lets the desktop show through.",
        Paper = "Paper",
        Spacing = "Spacing",
        SpacingHelp = "How far apart the paper's lines or dots are.",
        PenColor = "Pen colour",
        PenColorHelp = "The pen's colour while the board is shown; nothing for none. Needs a board colour.",
        Contrast = "Contrasting pen",
        ContrastHelp = "Without a pen colour, the pen takes one that stands out on the board; off, it keeps yours.",
        Pinned = "Pinned",
        PinnedHelp = "Listed first in the boards panel.",
        Saved = "Saved",
        SavedHelp = "Its pages are saved with the session; off, they last until the overlay stops.",
        UnnamedTemplate = "Unnamed template",
        AddTemplate = "+ New template",
        DefaultModeBoard = "The default mode's board",
        Undo = "Undo",
        BuiltIn = "Built-in",
        Customised = "Customized",
        Yours = "Yours",
        StartBoard = "Start board",
        PreviewHelp = "Drawn with the overlay's own paper and ink, so this is what a new board from the template looks like.",
        Customise = "Customize",
        ResetBuiltIn = "Reset to built-in",
        Actions = "Template actions",
        Edit = "Edit",
        Duplicate = "Duplicate",
        UseStart = "Use as start board",
        Delete = "Delete…",
        DeleteTemplate = "Delete template",
        GalleryKeywords = "gallery preview sample duplicate copy customize customise built-in delete start",
        DeleteQuestionFormat = "Delete “{0}”? New boards stop offering it. Boards already made from it keep their look.",
        CopyNameFormat = "{0} copy",
        NumberedCopyNameFormat = "{0} copy {1}",
        DuplicateIdFormat = "Another template has the ID {0}. The template keeps its last usable settings until this is fixed.",
        TemplateCaptionFormat = "{0} · {1}",
        UnknownBoardFormat = "{0} (no such board)",
        RemovedFormat = "Removed “{0}”.",
        UndoRemovalFormat = "Undo removing {0}",
        Papers = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            ["plain"] = "Plain",
            ["grid"] = "Grid",
            ["dots"] = "Dots",
            ["lines"] = "Lines",
            ["isometric-lines"] = "Isometric lines",
            ["isometric-dots"] = "Isometric dots"
        }.ToFrozenDictionary( StringComparer.Ordinal ),
        Shipped = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            ["overlay"] = "Transparent",
            ["whiteboard"] = "Whiteboard",
            ["blackboard"] = "Blackboard",
            ["graph-paper"] = "Graph paper",
            ["blueprint"] = "Blueprint"
        }.ToFrozenDictionary( StringComparer.Ordinal ),
        Problems = new Dictionary<BoardTemplateProblem, string>
        {
            [BoardTemplateProblem.InvalidId] = "An ID needs 1 to 32 lowercase letters, digits or hyphens, with no hyphen first, last or doubled. " +
                                                "The template keeps its last usable settings until this is fixed.",
            [BoardTemplateProblem.InvalidName] = "A name needs 1 to 64 characters. The template keeps its last usable settings until this is fixed.",
            [BoardTemplateProblem.InvalidColor] = "A colour is #rrggbb or #rrggbbaa, or nothing for none. " +
                                                   "The template keeps its last usable settings until this is fixed.",
            [BoardTemplateProblem.InvalidPenColor] = "A pen colour is #rrggbb or #rrggbbaa, or nothing for none. " +
                                                      "The template keeps its last usable settings until this is fixed.",
            [BoardTemplateProblem.UnknownPaper] = "Paper is plain, grid, dots, lines, isometric-lines or isometric-dots. " +
                                                   "The template keeps its last usable settings until this is fixed.",
            [BoardTemplateProblem.InvalidSpacing] = "Spacing is 8 to 200. The template keeps its last usable settings until this is fixed.",
            [BoardTemplateProblem.PenNeedsBoardColor] = "A pen colour needs a board colour; a board the desktop shows through keeps your pen. " +
                                                        "The template keeps its last usable settings until this is fixed.",
            [BoardTemplateProblem.InvalidDesktopBoard] = "The live desktop's board has no colour and plain paper. " +
                                                          "The template keeps its last usable settings until this is fixed."
        }.ToFrozenDictionary( )
    };
}
