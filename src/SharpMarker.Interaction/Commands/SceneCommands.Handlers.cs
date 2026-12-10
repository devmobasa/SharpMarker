using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class SceneCommands
{
    /// <summary>Moving between pages and changing one, declared before the table that reads it, as static fields start in order.</summary>
    private static readonly Func<SceneCommands, CommandCall, Outcome> PageChanging = static ( scenes, call ) => scenes.ChangePage( call.Name, call.Value );

    /// <summary>A change to a board or to the pages on it; declared before the table that reads it.</summary>
    private static readonly Func<SceneCommands, CommandCall, Outcome> BoardChanging = static ( scenes, call ) => scenes.ManageBoards( call.Name, call.Value );

    /// <summary>Opening another board; declared before the table that reads it.</summary>
    private static readonly Func<SceneCommands, CommandCall, Outcome> BoardOpening = static ( scenes, call ) => scenes.GoToBoard( call.Name, call.Value );

    /// <summary>The page commands by id. Most share <see cref="ChangePage"/>, which works out the change from the name.</summary>
    internal static CommandTable<SceneCommands> PageHandlers { get; } = new(
    [
        (CommandNames.ToggleSceneList, static ( scenes, _ ) => scenes.ToggleSceneList( )),
        (CommandNames.BackToLastPage, static ( scenes, _ ) => scenes.BackToLastPage( )),
        (CommandNames.RenameScene, static ( scenes, call ) => scenes.RenameScene( call.Name, call.Value )),
        (CommandNames.PreviousScene, PageChanging),
        (CommandNames.NextScene, PageChanging),
        (CommandNames.NewScene, PageChanging),
        (CommandNames.DuplicateScene, PageChanging),
        (CommandNames.MoveSceneEarlier, PageChanging),
        (CommandNames.MoveSceneLater, PageChanging),
        (CommandNames.DeleteScene, PageChanging),
        (CommandNames.RestoreDeletedScene, PageChanging)
    ] );

    /// <summary>A page command that no row takes goes the way of the page changes, as before, and is refused there.</summary>
    internal Outcome SceneCommand( CommandCall call ) => PageHandlers.Run( this, call ) ?? PageChanging( this, call );

    private Outcome BackToLastPage( ) => SwitchScene( _owner.PaletteHistory.RecentPages.FirstOrDefault( ) );

    /// <summary>
    /// The board commands by id. The board editor and renaming ask first unless a value gives the edit; the changes to boards and their pages
    /// share <see cref="ManageBoards"/>, and the switches <see cref="GoToBoard"/>; the slot keys read their slot out of the name, so they are a
    /// family.
    /// </summary>
    internal static CommandTable<SceneCommands> BoardHandlers { get; } = new(
    [
        (CommandNames.EditBoard, static ( scenes, call ) => scenes.EditBoard( call.Value )),
        (CommandNames.RenameBoard, static ( scenes, call ) => scenes.RenameBoard( call.Value )),
        (CommandNames.NewBoard, BoardChanging),
        (CommandNames.PinBoard, BoardChanging),
        (CommandNames.MoveBoardEarlier, BoardChanging),
        (CommandNames.MoveBoardLater, BoardChanging),
        (CommandNames.DeleteBoard, BoardChanging),
        (CommandNames.RestoreDeletedBoard, BoardChanging),
        (CommandNames.DuplicateBoard, BoardChanging),
        (CommandNames.MovePageToBoard, BoardChanging),
        (CommandNames.CopyPageToBoard, BoardChanging),
        (CommandNames.BoardSwitchRecent, BoardOpening),
        (CommandNames.ToggleWhiteboard, BoardOpening),
        (CommandNames.ToggleBlackboard, BoardOpening),
        (CommandNames.PreviousBoard, BoardOpening),
        (CommandNames.NextBoard, BoardOpening),
        (CommandNames.SwitchBoard, BoardOpening),
        (CommandNames.ReturnToTransparent, BoardOpening)
    ],
    new CommandFamily<SceneCommands>( IsBoardSlot, BoardOpening ) );

    /// <summary>A board command that no row or family takes opens the board <see cref="GoToBoard"/> finds for it, as before.</summary>
    internal Outcome BoardCommand( CommandCall call ) => BoardHandlers.Run( this, call ) ?? BoardOpening( this, call );

    private static bool IsBoardSlot( string name ) => name.StartsWith( ProtocolNames.SwitchBoard, StringComparison.Ordinal );

    /// <summary>
    /// The view commands by id. Every one first ends a touch view in progress, including the freezes. The zoom steps zoom about
    /// where the command acts, or the pointer.
    /// </summary>
    internal static CommandTable<SceneCommands> ZoomHandlers { get; } = new(
    [
        (CommandNames.ToggleFreeze, static ( scenes, _ ) => scenes.ToggleFreeze( everyMonitor: true )),
        (CommandNames.ToggleFreezeMonitor, static ( scenes, _ ) => scenes.ToggleFreeze( everyMonitor: false )),
        (CommandNames.ResetZoom, static ( scenes, _ ) => scenes.ResetZoom( )),
        (CommandNames.ResetCanvasPosition, static ( scenes, _ ) => scenes.ResetCanvasPosition( )),
        (CommandNames.ToggleZoomLock, static ( scenes, _ ) => scenes.ToggleZoomLock( )),
        (CommandNames.RefreshZoomCapture, static ( scenes, _ ) => scenes.RefreshZoomCapture( )),
        (CommandNames.ZoomIn, static ( scenes, call ) => scenes.ZoomBy( ZoomInStep, scenes.Anchor( call ) )),
        (CommandNames.ZoomOut, static ( scenes, call ) => scenes.ZoomBy( ZoomOutStep, scenes.Anchor( call ) ))
    ] );

    /// <summary>A view command that no row takes zooms out, as the last case of the switch before did.</summary>
    internal Outcome ZoomCommand( CommandCall call ) => ZoomHandlers.Run( this, call ) ?? ZoomBy( ZoomOutStep, Anchor( call ) );

    /// <summary>Even a refused reset at a pending 100% spends touch before command admission, so later frames cannot restore its target.</summary>
    /// <remarks>Navigation also retires touch before admission, including a refused move between pages, boards or monitors.
    /// History and replay compute their results from the session after the touch view settles, before any publication.</remarks>
    internal Outcome EndTouchForViewCommand( string name )
    {
        var command = Commands.Get( name );
        var changesView = ZoomHandlers.Commands.ContainsKey( command.Id ) || IsViewNavigation( name ) || IsHistoryReplay( name );
        if ( changesView )
        {
            _owner.Panels.SettlePillMotion( );
        }

        return changesView ? _owner.TouchInput.EndForViewCommand( ) : Outcome.Ignored;
    }

    private static bool IsHistoryReplay( string name ) => name is
        CommandNames.Undo or
        CommandNames.Redo or
        CommandNames.UndoAll or
        CommandNames.RedoAll or
        CommandNames.UndoAllDelayed or
        CommandNames.RedoAllDelayed or
        CommandNames.CustomUndo or
        CommandNames.CustomRedo or
        CommandNames.ReplayDrawing or
        CommandNames.ExportReplayGif or
        CommandNames.ExportReplayMp4;

    /// <summary>Navigation includes replacing the shown page or its backdrop, as well as choosing another page, board or monitor.</summary>
    private static bool IsViewNavigation( string name ) => IsBoardSlot( name ) || name is
        CommandNames.BackToLastPage or
        CommandNames.PreviousScene or
        CommandNames.NextScene or
        CommandNames.NewScene or
        CommandNames.DuplicateScene or
        CommandNames.DeleteScene or
        CommandNames.RestoreDeletedScene or
        CommandNames.BoardSwitchRecent or
        CommandNames.ToggleWhiteboard or
        CommandNames.ToggleBlackboard or
        CommandNames.PreviousBoard or
        CommandNames.NextBoard or
        CommandNames.SwitchBoard or
        CommandNames.ReturnToTransparent or
        CommandNames.NewBoard or
        CommandNames.DuplicateBoard or
        CommandNames.DeleteBoard or
        CommandNames.RestoreDeletedBoard or
        CommandNames.MovePageToBoard or
        CommandNames.FocusNextOutput or
        CommandNames.FocusPrevOutput;

    private const float ZoomInStep = 1.2f;

    private const float ZoomOutStep = 1 / ZoomInStep;

    private Point2 Anchor( CommandCall call ) => call.Anchor ?? _owner.Held.Pointer;
}
