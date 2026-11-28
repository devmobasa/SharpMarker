namespace SharpMarker.Configurator;

/// <summary>Control names on the Boards page: the add button, the removal notice, and the controls of each template's card.</summary>
internal static class BoardsNames
{
    internal const string AddTemplate = "add_board_template";

    internal const string Removed = "boards_removed";

    internal const string Undo = "boards_undo_remove";

    internal const string TemplateWord = "template";

    internal const string Name = "name";

    internal const string Id = "id";

    internal const string Color = "color";

    internal const string Paper = "paper";

    internal const string Spacing = "spacing";

    internal const string PenColor = "penColor";

    internal const string Contrast = "contrast";

    internal const string Pinned = "pinned";

    internal const string Persist = "persist";

    internal const string Card = "card";

    internal const string Remove = "remove";

    internal const string Gallery = "boards_gallery";

    internal const string Editor = "boards_editor";

    internal const string LargePreview = "boards_preview";

    internal const string Customise = "boards_customise";

    internal const string Select = "select";

    internal const string Thumbnail = "thumbnail";

    internal const string StartChip = "start";

    internal const string Menu = "menu";

    internal const string Edit = "edit";

    internal const string Duplicate = "duplicate";

    internal const string UseStart = "use_start";

    internal const string Reset = "reset";

    internal const string CopySuffix = "-copy";

    internal static string GalleryPart( string id, string part ) => Gallery + NameParts.Separator + id + NameParts.Separator + part;

    /// <summary>What names every control of a template's card: the number the card was given, and a separator.</summary>
    internal static string Scope( int number ) => NameParts.Numbered( TemplateWord, number ) + NameParts.Separator;

    /// <summary>The name of one control of a template's card.</summary>
    internal static string Template( int number, string part ) => Scope( number ) + part;
}
