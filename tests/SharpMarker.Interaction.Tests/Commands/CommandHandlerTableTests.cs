using SharpMarker.Config;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// <c>CanvasCommands.Run</c> gives a command to the palette, to one of its own handlers, or to the handler of the command's category,
/// which runs it by a row of its table or a family that takes its name. Every command must reach exactly one of these, so a new command
/// without a handler fails here instead of falling through to a handler's default, and a row in a table its category never reaches fails
/// too.
/// </summary>
public sealed class CommandHandlerTableTests
{
    /// <summary>The handler tables, each with the categories the category step of <c>Run</c> gives its handler.</summary>
    private static readonly HandlerTable[] Tables =
    [
        Describe( "style", StyleCommands.StyleHandlers, CommandCategoryId.Style ),
        Describe( "edit", CanvasCommands.EditHandlers, CommandCategoryId.Edit ),
        Describe( "pages", SceneCommands.PageHandlers, CommandCategoryId.Pages ),
        Describe( "boards", SceneCommands.BoardHandlers, CommandCategoryId.Boards ),
        Describe( "presentation", ChromeCommands.PresentationHandlers, CommandCategoryId.Present ),
        Describe( "toolbar", ChromeCommands.ToolbarHandlers, CommandCategoryId.Toolbar ),
        Describe( "zoom", SceneCommands.ZoomHandlers, CommandCategoryId.Zoom ),
        Describe( "app", CanvasCommands.AppHandlers, CommandCategoryId.App ),
        Describe( "input", CanvasCommands.InputHandlers, CommandCategoryId.Input, CommandCategoryId.Session, CommandCategoryId.Share,
            CommandCategoryId.Tools, CommandCategoryId.View )
    ];

    [Fact]
    public void EveryCommandReachesExactlyOneHandler( )
    {
        var failures = new List<string>( );
        foreach ( var command in CommandSpecifications.All )
        {
            var handlers = HandlersOf( command );
            if ( handlers.Count != 1 )
            {
                failures.Add( command.Name + ": " + (handlers.Count == 0 ? "no handler" : string.Join( ", ", handlers )) );
            }
        }

        Assert.Empty( failures );
    }

    [Fact]
    public void EveryCommandATableNamesBelongsToACategoryItsHandlerIsGiven( )
    {
        var failures = new List<string>( );
        foreach ( var table in Tables )
        {
            foreach ( var id in table.Ids )
            {
                var command = CommandSpecifications.ById[id];
                if ( !table.Categories.Contains( command.CategoryId ) )
                {
                    failures.Add( table.Name + " names " + command.Name + " of " + command.CategoryId );
                }
            }
        }

        Assert.Empty( failures );
    }

    [Fact]
    public void TheCommandsThatKeepAStylePreviewAreTheOnesItsListNamed( )
    {
        string[] expected =
        [
            "undo", "redo", "undo_all", "redo_all", "save_session", "toggle_floating_badge", "toggle_zoom_chip", "focus_next_output",
            "focus_prev_output", "set_font_family"
        ];

        var names = CanvasCommands.KeepStylePreview.Select( id => CommandSpecifications.ById[id].Name );

        Assert.Equal( expected.Order( ), names.Order( ) );
    }

    /// <summary>
    /// Where <c>Run</c> may give the command: the palette, for its own commands; the canvas's own handlers; a row of any table, though only
    /// its category's table is asked; and a family of its category's table.
    /// </summary>
    private static List<string> HandlersOf( CommandSpecification command )
    {
        var handlers = new List<string>( );
        if ( command.Id.Value == PaletteCommandNames.Id( command.Name ) )
        {
            handlers.Add( "palette" );
        }

        if ( CanvasCommands.OwnHandlers.ContainsKey( command.Id ) )
        {
            handlers.Add( "own" );
        }

        foreach ( var table in Tables )
        {
            if ( table.Ids.Contains( command.Id ) )
            {
                handlers.Add( table.Name + " row" );
            }

            if ( table.Categories.Contains( command.CategoryId ) && table.Takes( command.Name ) )
            {
                handlers.Add( table.Name + " family" );
            }
        }

        return handlers;
    }

    private static HandlerTable Describe<TOwner>( string name, CommandTable<TOwner> table, params CommandCategoryId[] categories ) =>
        new( name, categories, [.. table.Commands.Keys], command => table.Families.Any( family => family.Takes( command ) ) );

    private sealed record HandlerTable( string Name, CommandCategoryId[] Categories, CommandId[] Ids, Func<string, bool> Takes );
}
