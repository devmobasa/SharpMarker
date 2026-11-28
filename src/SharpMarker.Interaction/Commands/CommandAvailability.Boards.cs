using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Commands;

internal static partial class CommandAvailability
{
    /// <summary>
    /// What stops a board command, for the board its value names or else the shown one: the limits, the live desktop's board, an empty bin, a
    /// page that shows its board already, or the ends of the boards listed beside it, the pinned or the others.
    /// </summary>
    private static Availability Boards( string name, CommandContext context )
    {
        var document = context.Session.Document;
        var aimed = name is CommandNames.SwitchBoard or CommandNames.MovePageToBoard or CommandNames.CopyPageToBoard
            ? null
            : context.Value switch
            {
                BoardId id => document.FindBoard( id ),
                BoardShift shift => document.FindBoard( shift.Board ),
                _ => null
            };

        var board = aimed ?? document.ActiveBoard;
        var (place, listed) = PlaceAmongAlike( document, board );
        var places = context.Value is BoardShift { Places: var count } ? count : 1;
        var slot = name.StartsWith( ProtocolNames.SwitchBoard, StringComparison.Ordinal ) ? name[^1] - '0' : 0;

        return name switch
        {
            CommandNames.DuplicateBoard when board.Id == BoardId.Overlay => new( RefusalReason.InvalidValue,
                context.UiText.Refusals.LiveDesktopBoardCannotBeDuplicated ),
            CommandNames.NewBoard or CommandNames.DuplicateBoard when document.Boards.Length >= context.BoardLimit => new( RefusalReason.BoardLimit,
                context.UiText.Refusals.BoardLimit( context.BoardLimit ) ),
            CommandNames.DuplicateBoard when DocumentEdits.Full( document ) ||
                                             document.Scenes.Length -
                                             1 +
                                             document
                                                 .PagesOf( board.Id )
                                                 .Count( ) >
                                             DocumentEdits.SceneLimit => new( RefusalReason.SceneLimit,
                context.UiText.Refusals.PageLimit( DocumentEdits.SceneLimit ) ),
            CommandNames.DeleteBoard when board.Id == BoardId.Overlay => new( RefusalReason.InvalidValue, context.UiText.Refusals.TheLiveDesktopSBoardStays ),
            CommandNames.RestoreDeletedBoard when document.DeletedBoards.IsEmpty => new( RefusalReason.NoDeletedBoard,
                context.UiText.Refusals.NoDeletedBoard ),
            CommandNames.UseBoardLook when Page( context )
                .Background is not (TransparentBackground or BoardBackground) => new( RefusalReason.InvalidValue,
                context.UiText.Refusals.ThisPageShowsItsBoardAlready ),
            CommandNames.MoveBoardEarlier when place - places < 0 => new( RefusalReason.FirstBoard,
                board.Pinned ? context.UiText.Refusals.AlreadyTheFirstPinnedBoard : context.UiText.Refusals.AlreadyTheFirstBoard ),
            CommandNames.MoveBoardLater when place + places > listed - 1 => new( RefusalReason.LastBoard,
                board.Pinned ? context.UiText.Refusals.AlreadyTheLastPinnedBoard : context.UiText.Refusals.AlreadyTheLastBoard ),
            CommandNames.PreviousBoard or CommandNames.NextBoard when document.Boards.Length < 2 => new( RefusalReason.NoBoard,
                 context.UiText.Refusals.NoOtherBoard ),
            CommandNames.EditBoard => Availability.Yes,
            _ when slot > document.Boards.Length && !context.AutoCreateBoards => new( RefusalReason.NoBoard, context.UiText.Refusals.NoBoard( slot ) ),
            _ when slot > document.Boards.Length && slot > context.BoardLimit => new( RefusalReason.BoardLimit,
                context.UiText.Refusals.BoardLimit( context.BoardLimit ) ),
            _ when context.Value is BoardId target => Toward( name, target, context.Scene, context ),
            _ when context.Value is PageTransfer transfer => Toward( name, transfer.Board, Page( context ), context ),
            _ => Availability.Yes
        };
    }

    /// <summary>The page a page command is for: the one its value names, else the shown one.</summary>
    private static Scene Page( CommandContext context )
    {
        var id = context.Value switch
        {
            SceneId page => page,
            PageTransfer transfer => transfer.Page,
            PageShift shift => shift.Page,
            _ => context.Scene.Id
        };

        foreach ( var page in context.Session.Document.Scenes )
        {
            if ( page.Id == id )
            {
                return page;
            }
        }

        return context.Scene;
    }

    /// <summary>Where a board stands among the boards pinned as it is, or among the others, counted from 0, and how many those are.</summary>
    private static (int Place, int Count) PlaceAmongAlike( Document document, Board board )
    {
        var place = -1;
        var count = 0;
        foreach ( var item in document.Boards )
        {
            if ( item.Pinned != board.Pinned )
            {
                continue;
            }

            if ( item == board )
            {
                place = count;
            }

            count++;
        }

        return (place, count);
    }

    /// <summary>Whether no live page holds anything to export: of <paramref name="board"/>, or of every board.</summary>
    private static bool AreBlank( Document document, BoardId? board = null )
    {
        foreach ( var page in document.Scenes )
        {
            if ( (board is null || page.Board == board) && !document.IsBlank( page ) )
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// What stops opening a board or moving or copying <paramref name="page"/> to it: an empty board or a copy at the page limit, the live
    /// desktop's only page moving away at the limit, or a picture going over the live desktop.
    /// </summary>
    private static Availability Toward( string name, BoardId target, Scene page, CommandContext context )
    {
        var document = context.Session.Document;
        var full = DocumentEdits.Full( document );
        var alone = page.Board == BoardId.Overlay &&
                    document.PagePlace( page )
                        .Count ==
                    1;

        var picture = name == CommandNames.MovePageToBoard
            ? !DocumentEdits.MayStandOnOverlay( context.Session, page )
            : !DocumentEdits.Overlaid( page.Background );

        return name switch
        {
            CommandNames.SwitchBoard when full &&
                                          document.FindBoard( target )
                                              ?.ActivePage is null => new( RefusalReason.SceneLimit,
                                                   context.UiText.Refusals.PageLimit( DocumentEdits.SceneLimit ) ),
            CommandNames.CopyPageToBoard when full => new( RefusalReason.SceneLimit, context.UiText.Refusals.PageLimit( DocumentEdits.SceneLimit ) ),
            CommandNames.MovePageToBoard when full && alone => new( RefusalReason.SceneLimit, context.UiText.Refusals.PageLimit( DocumentEdits.SceneLimit ) ),
            CommandNames.MovePageToBoard or CommandNames.CopyPageToBoard when target == BoardId.Overlay && picture => new( RefusalReason.InvalidValue,
                context.UiText.Refusals.APictureStaysOffTheLiveDesktop ),
            _ => Availability.Yes
        };
    }

    private static Availability Scenes( CommandDef command, CommandContext context )
    {
        if ( command.Specification.CategoryId == CommandGroups.Boards )
        {
            return Boards( command.Name, context );
        }

        // Pages are scoped to their board: the first and last are the board's own.
        var document = context.Session.Document;
        var (index, count) = document.PagePlace( Page( context ) );
        var places = context.Value is PageShift { Places: var shifted } ? shifted : 1;

        return command.Name switch
        {
            CommandNames.BackToLastPage when !context.HasLastPage => new( RefusalReason.FirstScene, context.UiText.Refusals.NoPageToGoBackTo ),
            CommandNames.PreviousScene when index == 0 => new( RefusalReason.FirstScene, context.UiText.Refusals.AlreadyAtTheFirstPage ),
            CommandNames.MoveSceneEarlier when index - places < 0 => new( RefusalReason.FirstScene, context.UiText.Refusals.AlreadyAtTheFirstPage ),
            CommandNames.NextScene when index == count - 1 => new( RefusalReason.LastScene, context.UiText.Refusals.AlreadyAtTheLastPage ),
            CommandNames.MoveSceneLater when index + places > count - 1 => new( RefusalReason.LastScene, context.UiText.Refusals.AlreadyAtTheLastPage ),
            CommandNames.RestoreDeletedScene when context.Session.Document.DeletedScenes.IsEmpty => new( RefusalReason.NoDeletedScene,
                context.UiText.Refusals.NoDeletedPage ),
            CommandNames.SaveScenePdf or CommandNames.ExportSvgPage when context.Session.Document.IsBlank( context.Scene ) => new(
                RefusalReason.NothingToExport,
                context.UiText.Refusals.NothingOnThisPageToExport ),
            CommandNames.SaveBoardPdf or CommandNames.ExportSvgBoard when AreBlank( document, context.Scene.Board ) => new(
                RefusalReason.NothingToExport,
                context.UiText.Refusals.NothingOnThisBoardToExport ),
            CommandNames.SaveAllScenesPdf when AreBlank( document ) => new( RefusalReason.NothingToExport,
                context.UiText.Refusals.NothingOnAnyPageToExport ),
            CommandNames.NewScene or CommandNames.DuplicateScene when DocumentEdits.Full( document ) => new( RefusalReason.SceneLimit,
                context.UiText.Refusals.PageLimit( DocumentEdits.SceneLimit ) ),
            CommandNames.ImportImageScene or CommandNames.PasteImageScene or CommandNames.ImportPdf when context is { Busy: true } or { Gesture: true } => new(
                RefusalReason.Busy,
                context.UiText.Refusals.FinishTheCurrentOperationBeforeImportingAnImage ),
            CommandNames.OpenCommandPalette when context is { Gesture: true, FreeformDraft: false, Cropping: false } => new( RefusalReason.Busy,
                context.UiText.Refusals.FinishTheCurrentGestureFirst ),

            // The menu would open over a stroke or drag that still has the pointer, and Escape would cancel that instead of closing it.
            // A palette row runs on its release, when no button is down any more.
            CommandNames.ToggleRadialMenu when context is { PointerGesture: true } or { ButtonsHeld: true } => new( RefusalReason.Busy,
                context.UiText.Refusals.FinishThePointerInteractionFirst ),
            _ => Availability.Yes
        };
    }
}
