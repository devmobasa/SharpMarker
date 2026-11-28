namespace SharpMarker.Config;

public enum CommandCategoryId
{
    App, Boards, Edit, Input, Pages, Present, Session, Share, Style, Toolbar, Tools, Zoom, View
}

public static partial class CommandGroups
{
    public const CommandCategoryId App = CommandCategoryId.App;

    public const CommandCategoryId Boards = CommandCategoryId.Boards;

    public const CommandCategoryId Edit = CommandCategoryId.Edit;

    public const CommandCategoryId Input = CommandCategoryId.Input;

    public const CommandCategoryId Pages = CommandCategoryId.Pages;

    public const CommandCategoryId Present = CommandCategoryId.Present;

    public const CommandCategoryId Session = CommandCategoryId.Session;

    public const CommandCategoryId Share = CommandCategoryId.Share;

    public const CommandCategoryId Style = CommandCategoryId.Style;

    public const CommandCategoryId Toolbar = CommandCategoryId.Toolbar;

    public const CommandCategoryId Tools = CommandCategoryId.Tools;

    public const CommandCategoryId Zoom = CommandCategoryId.Zoom;

    public static string Caption( CommandCategoryId id ) => id switch
    {
        CommandCategoryId.App => "App",
        CommandCategoryId.Boards => "Boards",
        CommandCategoryId.Edit => "Edit",
        CommandCategoryId.Input => "Input",
        CommandCategoryId.Pages => "Pages",
        CommandCategoryId.Present => "Present",
        CommandCategoryId.Session => "Session",
        CommandCategoryId.Share => "Share",
        CommandCategoryId.Style => "Style",
        CommandCategoryId.Toolbar => "Toolbar",
        CommandCategoryId.Tools => "Tools",
        CommandCategoryId.Zoom => "Zoom",
        CommandCategoryId.View => "View",
        _ => throw new ArgumentOutOfRangeException( nameof( id ) )
    };

    public static string Key( CommandCategoryId id ) => id switch
    {
        CommandCategoryId.App => "app",
        CommandCategoryId.Boards => "boards",
        CommandCategoryId.Edit => "edit",
        CommandCategoryId.Input => "input",
        CommandCategoryId.Pages => "pages",
        CommandCategoryId.Present => "present",
        CommandCategoryId.Session => "session",
        CommandCategoryId.Share => "share",
        CommandCategoryId.Style => "style",
        CommandCategoryId.Toolbar => "toolbar",
        CommandCategoryId.Tools => "tools",
        CommandCategoryId.Zoom => "zoom",
        CommandCategoryId.View => "view",
        _ => throw new ArgumentOutOfRangeException( nameof( id ) )
    };
}
