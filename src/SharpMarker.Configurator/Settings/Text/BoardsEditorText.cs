using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// Board editor captions and complete messages for structured template problems, with one instance for each language. A property whose name
/// ends in <c>Format</c> is a pattern that only the methods of this class fill in.
/// </summary>
public sealed partial class BoardsEditorText
{
    public required string Templates { get; init; }

    public required string TemplatesHelp { get; init; }

    public required string Name { get; init; }

    public required string NameHelp { get; init; }

    public required string Id { get; init; }

    public required string IdHelp { get; init; }

    public required string Color { get; init; }

    public required string ColorHelp { get; init; }

    public required string Paper { get; init; }

    public required string Spacing { get; init; }

    public required string SpacingHelp { get; init; }

    public required string PenColor { get; init; }

    public required string PenColorHelp { get; init; }

    public required string Contrast { get; init; }

    public required string ContrastHelp { get; init; }

    public required string Pinned { get; init; }

    public required string PinnedHelp { get; init; }

    public required string Saved { get; init; }

    public required string SavedHelp { get; init; }

    public required string UnnamedTemplate { get; init; }

    public required string AddTemplate { get; init; }

    public required string DefaultModeBoard { get; init; }

    public required string Undo { get; init; }

    public required string BuiltIn { get; init; }

    public required string Customised { get; init; }

    public required string Yours { get; init; }

    public required string StartBoard { get; init; }

    public required string PreviewHelp { get; init; }

    public required string Customise { get; init; }

    public required string ResetBuiltIn { get; init; }

    public required string Actions { get; init; }

    public required string Edit { get; init; }

    public required string Duplicate { get; init; }

    public required string UseStart { get; init; }

    public required string Delete { get; init; }

    public required string DeleteTemplate { get; init; }

    public required string GalleryKeywords { get; init; }

    public required string DeleteQuestionFormat { get; init; }

    public required string CopyNameFormat { get; init; }

    public required string NumberedCopyNameFormat { get; init; }

    public required string DuplicateIdFormat { get; init; }

    public required string TemplateCaptionFormat { get; init; }

    public required string UnknownBoardFormat { get; init; }

    public required string RemovedFormat { get; init; }

    public required string UndoRemovalFormat { get; init; }

    public required IReadOnlyDictionary<string, string> Papers { get; init; }

    public required IReadOnlyDictionary<string, string> Shipped { get; init; }

    public required IReadOnlyDictionary<BoardTemplateProblem, string> Problems { get; init; }

    public string DeleteQuestion( string name ) => string.Format( CultureInfo.InvariantCulture, DeleteQuestionFormat, name );

    public string CopyName( string name, int number ) =>
        string.Format( CultureInfo.InvariantCulture, number == 1 ? CopyNameFormat : NumberedCopyNameFormat, name, number );

    public string DuplicateId( string id ) => string.Format( CultureInfo.InvariantCulture, DuplicateIdFormat, id );

    public string TemplateCaption( string id, string paper ) => string.Format( CultureInfo.InvariantCulture, TemplateCaptionFormat, id, paper );

    public string UnknownBoard( string id ) => string.Format( CultureInfo.InvariantCulture, UnknownBoardFormat, id );

    public string Removed( string name ) => string.Format( CultureInfo.InvariantCulture, RemovedFormat, name );

    public string UndoRemoval( string name ) => string.Format( CultureInfo.InvariantCulture, UndoRemovalFormat, name );
}
