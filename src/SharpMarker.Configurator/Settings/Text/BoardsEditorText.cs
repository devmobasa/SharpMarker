using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Board editor captions and complete messages for structured template problems.</summary>
public abstract class BoardsEditorText
{
    public abstract string Templates { get; }

    public abstract string TemplatesHelp { get; }

    public abstract string Name { get; }

    public abstract string NameHelp { get; }

    public abstract string Id { get; }

    public abstract string IdHelp { get; }

    public abstract string Color { get; }

    public abstract string ColorHelp { get; }

    public abstract string Paper { get; }

    public abstract string Spacing { get; }

    public abstract string SpacingHelp { get; }

    public abstract string PenColor { get; }

    public abstract string PenColorHelp { get; }

    public abstract string Contrast { get; }

    public abstract string ContrastHelp { get; }

    public abstract string Pinned { get; }

    public abstract string PinnedHelp { get; }

    public abstract string Saved { get; }

    public abstract string SavedHelp { get; }

    public abstract string UnnamedTemplate { get; }

    public abstract string AddTemplate { get; }

    public abstract string DefaultModeBoard { get; }

    public abstract string Undo { get; }

    public abstract string BuiltIn { get; }

    public abstract string Customised { get; }

    public abstract string Yours { get; }

    public abstract string StartBoard { get; }

    public abstract string PreviewHelp { get; }

    public abstract string Customise { get; }

    public abstract string ResetBuiltIn { get; }

    public abstract string Actions { get; }

    public abstract string Edit { get; }

    public abstract string Duplicate { get; }

    public abstract string UseStart { get; }

    public abstract string Delete { get; }

    public abstract string DeleteTemplate { get; }

    public abstract string GalleryKeywords { get; }

    public abstract string DeleteQuestion( string name );

    public abstract string CopyName( string name, int number );

    public abstract IReadOnlyDictionary<string, string> Papers { get; }

    public abstract IReadOnlyDictionary<string, string> Shipped { get; }

    public abstract IReadOnlyDictionary<BoardTemplateProblem, string> Problems { get; }

    public abstract string DuplicateId( string id );

    public abstract string TemplateCaption( string id, string paper );

    public abstract string UnknownBoard( string id );

    public abstract string Removed( string name );

    public abstract string UndoRemoval( string name );
}

public sealed class EnglishBoardsEditorText : BoardsEditorText
{
    private readonly string _duplicateId;

    private readonly string _templateCaption;

    private readonly string _unknownBoard;

    private readonly string _removed;

    private readonly string _undoRemoval;

    private readonly string _deleteQuestion;

    private readonly string _copyName;

    private readonly string _numberedCopyName;

    public EnglishBoardsEditorText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Templates = transform( "Board templates" );
        TemplatesHelp = transform( "A template with a shipped board's ID, such as whiteboard, sets that board in a new session; any " +
                                   "other is offered in New board › and can be a start board." );
        Name = transform( "Name" );
        NameHelp = transform( "Shown in New board › and the boards panel." );
        Id = transform( "ID" );
        IdHelp = transform( "Names the board for Start board and --mode." );
        Color = transform( "Colour" );
        ColorHelp = transform( "Nothing lets the desktop show through." );
        Paper = transform( "Paper" );
        Spacing = transform( "Spacing" );
        SpacingHelp = transform( "How far apart the paper's lines or dots are." );
        PenColor = transform( "Pen colour" );
        PenColorHelp = transform( "The pen's colour while the board is shown; nothing for none. Needs a board colour." );
        Contrast = transform( "Contrasting pen" );
        ContrastHelp = transform( "Without a pen colour, the pen takes one that stands out on the board; off, it keeps yours." );
        Pinned = transform( "Pinned" );
        PinnedHelp = transform( "Listed first in the boards panel." );
        Saved = transform( "Saved" );
        SavedHelp = transform( "Its pages are saved with the session; off, they last until the overlay stops." );
        UnnamedTemplate = transform( "Unnamed template" );
        AddTemplate = transform( "+ New template" );
        DefaultModeBoard = transform( "The default mode's board" );
        Undo = transform( "Undo" );
        BuiltIn = transform( "Built-in" );
        Customised = transform( "Customized" );
        Yours = transform( "Yours" );
        StartBoard = transform( "Start board" );
        PreviewHelp = transform( "Drawn with the overlay's own paper and ink, so this is what a new board from the template looks like." );
        Customise = transform( "Customize" );
        ResetBuiltIn = transform( "Reset to built-in" );
        Actions = transform( "Template actions" );
        Edit = transform( "Edit" );
        Duplicate = transform( "Duplicate" );
        UseStart = transform( "Use as start board" );
        Delete = transform( "Delete…" );
        DeleteTemplate = transform( "Delete template" );
        GalleryKeywords = transform( "gallery preview sample duplicate copy customize customise built-in delete start" );
        _deleteQuestion = transform( "Delete “{0}”? New boards stop offering it. Boards already made from it keep their look." );
        _copyName = transform( "{0} copy" );
        _numberedCopyName = transform( "{0} copy {1}" );
        _duplicateId = transform( "Another template has the ID {0}. The template keeps its last usable settings until this is fixed." );
        _templateCaption = transform( "{0} · {1}" );
        _unknownBoard = transform( "{0} (no such board)" );
        _removed = transform( "Removed “{0}”." );
        _undoRemoval = transform( "Undo removing {0}" );
        Papers = PaperCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ), StringComparer.Ordinal );
        Shipped = ShippedCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ), StringComparer.Ordinal );
        Problems = ProblemCaptions.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ) );
    }

    public override string Templates { get; }

    public override string TemplatesHelp { get; }

    public override string Name { get; }

    public override string NameHelp { get; }

    public override string Id { get; }

    public override string IdHelp { get; }

    public override string Color { get; }

    public override string ColorHelp { get; }

    public override string Paper { get; }

    public override string Spacing { get; }

    public override string SpacingHelp { get; }

    public override string PenColor { get; }

    public override string PenColorHelp { get; }

    public override string Contrast { get; }

    public override string ContrastHelp { get; }

    public override string Pinned { get; }

    public override string PinnedHelp { get; }

    public override string Saved { get; }

    public override string SavedHelp { get; }

    public override string UnnamedTemplate { get; }

    public override string AddTemplate { get; }

    public override string DefaultModeBoard { get; }

    public override string Undo { get; }

    public override string BuiltIn { get; }

    public override string Customised { get; }

    public override string Yours { get; }

    public override string StartBoard { get; }

    public override string PreviewHelp { get; }

    public override string Customise { get; }

    public override string ResetBuiltIn { get; }

    public override string Actions { get; }

    public override string Edit { get; }

    public override string Duplicate { get; }

    public override string UseStart { get; }

    public override string Delete { get; }

    public override string DeleteTemplate { get; }

    public override string GalleryKeywords { get; }

    public override string DeleteQuestion( string name ) => string.Format( CultureInfo.InvariantCulture, _deleteQuestion, name );

    public override string CopyName( string name, int number ) =>
        string.Format( CultureInfo.InvariantCulture, number == 1 ? _copyName : _numberedCopyName, name, number );

    public override IReadOnlyDictionary<string, string> Papers { get; }

    public override IReadOnlyDictionary<string, string> Shipped { get; }

    public override IReadOnlyDictionary<BoardTemplateProblem, string> Problems { get; }

    public override string DuplicateId( string id ) => string.Format( CultureInfo.InvariantCulture, _duplicateId, id );

    public override string TemplateCaption( string id, string paper ) => string.Format( CultureInfo.InvariantCulture, _templateCaption, id, paper );

    public override string UnknownBoard( string id ) => string.Format( CultureInfo.InvariantCulture, _unknownBoard, id );

    public override string Removed( string name ) => string.Format( CultureInfo.InvariantCulture, _removed, name );

    public override string UndoRemoval( string name ) => string.Format( CultureInfo.InvariantCulture, _undoRemoval, name );

    private static readonly IReadOnlyDictionary<string, string> PaperCaptions = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["plain"] = "Plain",
        ["grid"] = "Grid",
        ["dots"] = "Dots",
        ["lines"] = "Lines",
        ["isometric-lines"] = "Isometric lines",
        ["isometric-dots"] = "Isometric dots"
    };

    private static readonly IReadOnlyDictionary<string, string> ShippedCaptions = new Dictionary<string, string>( StringComparer.Ordinal )
    {
        ["overlay"] = "Transparent",
        ["whiteboard"] = "Whiteboard",
        ["blackboard"] = "Blackboard",
        ["graph-paper"] = "Graph paper",
        ["blueprint"] = "Blueprint"
    };

    private static readonly IReadOnlyDictionary<BoardTemplateProblem, string> ProblemCaptions = new Dictionary<BoardTemplateProblem, string>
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
    };
}
