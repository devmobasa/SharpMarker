using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Commands;

/// <summary>Which board a board command opens, and the commands that manage boards and move pages between them.</summary>
internal sealed partial class SceneCommands
{
    /// <summary>
    /// The board a command opens: Whiteboard's or Blackboard's, or the board before when pressed on it; the live desktop's; a board chosen in
    /// a menu; a slot in the listed order; or the previous or next listed board that would open. None, with a notice, when there is none.
    /// </summary>
    private BoardId? Target( string name, object? value )
    {
        var document = State.Session.Document;
        var shown = document.ActiveBoard.Id;
        if ( name == CommandNames.BoardSwitchRecent )
        {
            if ( State.PreviousBoard is { } recent && recent != shown && document.FindBoard( recent ) is not null )
            {
                return recent;
            }

            State.Notices.Tell( _owner.UiText.SceneNotices.NoRecentBoard );

            return null;
        }

        var listed = document
            .ListedBoards( )
            .Select( board => board.Id )
            .ToList( );

        if ( name is CommandNames.ToggleWhiteboard or CommandNames.ToggleBlackboard )
        {
            var own = name == CommandNames.ToggleWhiteboard ? BoardId.Whiteboard : BoardId.Blackboard;
            var back = State.PreviousBoard is { } previous && previous != own && document.FindBoard( previous ) is not null ? previous : BoardId.Overlay;

            return shown == own ? back : own;
        }

        if ( name is CommandNames.PreviousBoard or CommandNames.NextBoard )
        {
            return Neighbour( listed, shown, name == CommandNames.NextBoard ? 1 : -1 );
        }

        if ( name.StartsWith( ProtocolNames.SwitchBoard, StringComparison.Ordinal ) )
        {
            var slot = name[^1] - '0';
            if ( slot <= listed.Count )
            {
                return listed[slot - 1];
            }

            State.Notices.Tell( _owner.UiText.SceneNotices.NoBoard( slot ) );

            return null;
        }

        return name == CommandNames.SwitchBoard ? value as BoardId? : BoardId.Overlay;
    }

    /// <summary>The slot a board slot key names past the last listed board, when <c>boards.autoCreate</c> makes boards up to it; else none.</summary>
    private int? SlotToMake( string name ) =>
        State.Config.Boards.AutoCreate && name.StartsWith( ProtocolNames.SwitchBoard, StringComparison.Ordinal ) && name[^1] - '0' is var slot &&
        slot > State.Session.Document.ListedBoards( )
            .Count( )
            ? slot
            : null;

    /// <summary>
    /// As Wayscriber's <c>auto_create</c>: whiteboards made as New board makes them, each after the last board, until the slot has one, and
    /// that board opened, as one change. At the board limit nothing is made, and the limit is named.
    /// </summary>
    private EditResult<Session> MadeUpTo( Session session, int slot )
    {
        var made = new EditResult<Session>( session );
        while ( made.Value.Document.ListedBoards( )
                   .Count( ) <
               slot )
        {
            var document = made.Value.Document;
            made = BoardEdits.Create( made.Value, BoardTemplates.Whiteboard with { Name = BoardEdits.NewName( document ) }, State.Config.Boards.MaxCount,
                atEnd: true );
            if ( !made.Success )
            {
                return made;
            }
        }

        return BoardEdits.Switch( made.Value, made.Value.Document.ListedBoards( )
            .ElementAt( slot - 1 )
            .Id );
    }

    /// <summary>The next listed board each way, round the end, that would open: one that is empty at the page limit is passed by.</summary>
    private BoardId? Neighbour( List<BoardId> listed, BoardId shown, int step )
    {
        var start = listed.IndexOf( shown );
        for ( var offset = 1; offset < listed.Count; offset++ )
        {
            var candidate = listed[(start + step * offset + listed.Count * offset) % listed.Count];
            if ( Switched( candidate )
                .Success )
            {
                return candidate;
            }
        }

        State.Notices.Tell( _owner.UiText.SceneNotices.NoOtherBoardOpens );

        return null;
    }

    /// <summary>
    /// Adds, renames, pins, orders, deletes and restores boards, sets a page back to its board's look, and duplicates, deletes, orders, moves
    /// or copies a page: the shown board or page, or one of the boards panel's, given as the value.
    /// </summary>
    private Outcome ManageBoards( string name, object? value ) => Change( name, value, session => Managed( name, value, session ) );

    /// <summary>
    /// Makes a board or page change; a refused one changes nothing. One that leaves the shown page finishes what is in progress on it first, one
    /// that changes the shown page or its board in place finishes the text being typed and ends any capture, and one that changes neither,
    /// such as renaming a board that is not shown, leaves them alone.
    /// </summary>
    private Outcome Change( string name, object? value, Func<Session, EditResult<Session>> edit )
    {
        var trial = edit( State.Session );
        if ( !trial.Success )
        {
            _owner.Publisher.TellRefusal( trial.Refusal );

            return Outcome.Consumed;
        }

        if ( !AdmitBoardChange( name, edit ) )
        {
            return Outcome.Consumed;
        }

        var document = State.Session.Document;
        var after = trial.Value.Document;
        var leaves = after.Active.Id != State.Scene.Id || after.Active.Board != State.Scene.Board;
        var untouched = ReferenceEquals( after.Active, State.Scene ) && ReferenceEquals( after.ActiveBoard, document.ActiveBoard );
        var preparation = leaves ? FinishForSceneChange( keepExistingText: name == CommandNames.DuplicateBoard ) :
            untouched ? Outcome.Consumed : _owner.EndInProgress( InProgress.Text | InProgress.Capture, "Board changed" );

        var result = edit( State.Session );
        if ( !result.Success )
        {
            _owner.Publisher.TellRefusal( result.Refusal );

            return preparation.Combine( Outcome.Consumed );
        }

        var before = State.Session.Document;
        var page = State.Scene;
        var backdrop = State.Backdrop;
        var intent = BoardChangeIntent( name ) == PublicationIntent.NewContent ? PublicationIntent.AdmittedContent : PublicationIntent.Edit;
        if ( !_owner.Publisher.Publish( result.Value, intent, out var refusal ) )
        {
            if ( refusal != PublishResult.ShapeLimit )
            {
                State.Notices.Tell( _owner.UiText.SceneNotices.ThatChangeCouldNotBeMade );
            }

            return preparation.Combine( Outcome.Consumed );
        }

        Arrived( before.ActiveBoard );
        TellManaged( name, value, before );
        if ( State.Scene.Id == page.Id && State.Backdrop != backdrop )
        {
            // The shown page now shows something else, as when the board editor keeps a new look: a redaction still waiting for a frozen
            // desktop is kept as Secure, as Ctrl+Shift+T keeps it, so a capture of what it no longer shows is never applied.
            preparation = preparation.Combine( _owner.Redactions.Fail( deliberate: true ) );
        }

        var refresh = State.Scene.Id != page.Id || State.Backdrop != backdrop;

        return preparation.Combine( refresh ? RefreshForScene( ) : Outcome.Consumed );
    }

    /// <summary>Copying and templates introduce content; moving, editing and restoring keep content the document already had.</summary>
    private static PublicationIntent BoardChangeIntent( string name ) => name switch
    {
        CommandNames.NewBoard or CommandNames.DuplicateBoard or CommandNames.DuplicateScene or CommandNames.CopyPageToBoard => PublicationIntent.NewContent,
        _ => PublicationIntent.Edit
    };

    private bool AdmitBoardChange( string name, Func<Session, EditResult<Session>> edit )
    {
        var intent = BoardChangeIntent( name );
        if ( intent != PublicationIntent.NewContent )
        {
            return true;
        }

        var before = _owner.Text.PreparedSession( keepExistingText: name == CommandNames.DuplicateBoard );
        var prepared = edit( before );
        if ( !prepared.Success )
        {
            _owner.Publisher.TellRefusal( prepared.Refusal );

            return false;
        }

        return _owner.Publisher.AdmitPublication( prepared.Value, intent, before );
    }

    /// <summary>A board change, or with a page command a page change, for the board or page the value names, else the shown one.</summary>
    private EditResult<Session> Managed( string name, object? value, Session session )
    {
        if ( name is CommandNames.UseBoardLook
            or CommandNames.DuplicateScene
            or CommandNames.DeleteScene
            or CommandNames.MoveSceneEarlier
            or CommandNames.MoveSceneLater
            or CommandNames.MovePageToBoard
            or CommandNames.CopyPageToBoard )
        {
            return PageChange( name, value, session );
        }

        var document = session.Document;
        var board = value switch
        {
            BoardId id => id,
            BoardShift shift => shift.Board,
            _ => document.ActiveBoard.Id
        };

        if ( document.FindBoard( board ) is not { } subject )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        return name switch
        {
            CommandNames.NewBoard => Opened(
                BoardEdits.Create( session,
                    value is Board template
                        ? template with { Name = BoardEdits.NewName( document, template.Name ) }
                        : BoardTemplates.Whiteboard with { Name = BoardEdits.NewName( document ) }, State.Config.Boards.MaxCount ), document ),
            CommandNames.EditBoard => BoardEdits.Edit( session, ( Board ) value! ),
            CommandNames.RenameBoard => BoardEdits.Rename( session, board, ( string ) value! ),
            CommandNames.PinBoard => BoardEdits.Pin( session, board, !subject.Pinned ),
            CommandNames.MoveBoardEarlier or CommandNames.MoveBoardLater => BoardEdits.Reorder( session, board,
                (name == CommandNames.MoveBoardLater ? 1 : -1) * (value is BoardShift shift ? shift.Places : 1) ),
            CommandNames.DeleteBoard => BoardEdits.Delete( session, board, State.Clock.UtcNow ),
            CommandNames.DuplicateBoard => BoardEdits.Duplicate( session, board, State.Config.Boards.MaxCount ),
            _ => BoardEdits.Restore( session, State.Config.Boards.MaxCount )
        };
    }

    /// <summary>A page change for the page the value names, else the shown one; Move and Copy to board take the board as the value too.</summary>
    private EditResult<Session> PageChange( string name, object? value, Session session )
    {
        var page = value switch
        {
            SceneId id => id,
            PageTransfer transfer => transfer.Page,
            PageShift shift => shift.Page,
            _ => session.Document.ActiveScene
        };

        var target = value switch
        {
            BoardId id => id,
            PageTransfer transfer => transfer.Board,
            _ => ( BoardId? ) null
        };

        if ( name is CommandNames.MovePageToBoard or CommandNames.CopyPageToBoard && target is null )
        {
            return new( session, EditRefusal.MissingTarget );
        }

        return name switch
        {
            CommandNames.UseBoardLook => DocumentEdits.UseBoardLook( session, page, State.Kinds, State.Config.Drawing.UndoLimit ),
            CommandNames.DuplicateScene => DocumentEdits.Duplicate( session, page ),
            CommandNames.DeleteScene => DocumentEdits.Delete( session, page, State.Clock.UtcNow ),
            CommandNames.MoveSceneEarlier or CommandNames.MoveSceneLater => DocumentEdits.Reorder( session, page,
                (name == CommandNames.MoveSceneLater ? 1 : -1) * (value is PageShift shift ? shift.Places : 1) ),
            CommandNames.MovePageToBoard => TransferPage( session, page, target!.Value, value, copy: false ),
            _ => TransferPage( session, page, target!.Value, value, copy: true )
        };
    }

    private static EditResult<Session> TransferPage( Session session, SceneId page, BoardId board, object? value, bool copy )
    {
        var result = copy ? BoardEdits.CopyPage( session, page, board ) : BoardEdits.MovePage( session, page, board );
        if ( !result.Success || value is not PageTransfer { Anchor: { } anchor } transfer )
        {
            return result;
        }

        var moved = page;
        if ( copy )
        {
            moved = result.Value.Document.Scenes.First( scene => session.Document.Scenes.All( old => old.Id != scene.Id ) ).Id;
        }

        return BoardEdits.PlacePage( result.Value, moved, anchor, transfer.After );
    }

    /// <summary>The board just added opened at its first page; refused whole when it cannot open.</summary>
    internal static EditResult<Session> Opened( EditResult<Session> created, Document before ) => created.Success
        ? BoardEdits.Switch( created.Value, created.Value.Document.Boards.First( board => before.FindBoard( board.Id ) is null )
            .Id )
        : created;

    /// <summary>
    /// The notice a board or page change leaves, where the change is not plain to see, naming what it was made to. A deleted board or page
    /// offers Undo.
    /// </summary>
    private void TellManaged( string name, object? value, Document before )
    {
        var board = before.FindBoard( value as BoardId? ?? before.ActiveBoard.Id ) ?? before.ActiveBoard;
        var pageId = value switch
        {
            SceneId id => id,
            PageTransfer transfer => transfer.Page,
            _ => before.ActiveScene
        };

        var page = before.Scenes.FirstOrDefault( item => item.Id == pageId ) ?? before.Active;
        if ( name == CommandNames.DeleteBoard )
        {
            OfferBoardUndo( board.Name );

            return;
        }

        if ( name == CommandNames.DeleteScene )
        {
            OfferPageUndo( page.Name );

            return;
        }

        var target = value switch
        {
            BoardId id => State.Session.Document.FindBoard( id )
                ?.Name,
            PageTransfer transfer => State.Session.Document.FindBoard( transfer.Board )
                ?.Name,
            _ => null
        };

        var notice = name switch
        {
            CommandNames.RestoreDeletedBoard => _owner.UiText.SceneNotices.Restored( RestoredBoard( before ).Name ),
            CommandNames.DuplicateBoard => _owner.UiText.SceneNotices.BoardDuplicated( State.Session.Document.ActiveBoard.Name ),
            CommandNames.PinBoard => _owner.UiText.SceneNotices.PinnedBoard( board.Name, board.Pinned ),
            CommandNames.MovePageToBoard => _owner.UiText.SceneNotices.MovedTo( page.Name, target ),
            CommandNames.CopyPageToBoard => _owner.UiText.SceneNotices.CopiedTo( page.Name, target ),
            _ => null
        };

        if ( notice is not null )
        {
            State.Notices.Tell( notice );
        }
    }

    /// <summary>
    /// A board just deleted is named in a notice that offers Undo, as Wayscriber's is. Undo runs Restore deleted board, which brings back
    /// the board deleted last, so the notice stands only while that is still this board: restored some other way, even without a page
    /// change, as an empty board is, the notice goes rather than offer to restore a different one.
    /// </summary>
    private void OfferBoardUndo( string name )
    {
        var deleted = State.Session.Document.DeletedBoards[^1];

        OfferUndo( SurfaceNames.BoardDeletedToast, _owner.UiText.SceneNotices.BoardDeleted( name ), CommandNames.RestoreDeletedBoard,
            ( ) => State.Session.Document.DeletedBoards is [.., var last] && ReferenceEquals( last, deleted ) );
    }

    /// <summary>A page just deleted is named in a notice that offers Undo, which stands while that page is the one Undo would restore.</summary>
    private void OfferPageUndo( string name )
    {
        var deleted = State.Session.Document.DeletedScenes[^1].Scene.Id;

        OfferUndo( SurfaceNames.PageDeletedToast, _owner.UiText.SceneNotices.PageDeleted( name ), CommandNames.RestoreDeletedScene,
            ( ) => State.Session.Document.DeletedScenes is [.., var last] && last.Scene.Id == deleted );
    }

    private void OfferUndo( string toast, string message, string restore, Func<bool> stands ) =>
        _owner.Offer( toast, message, _owner.CommandButton( _owner.UiText.Feedback.Undo, restore ), stands: stands );

    /// <summary>The board a restore brought back, which an empty board is restored without showing; else the board shown.</summary>
    private Board RestoredBoard( Document before ) =>
        State.Session.Document.Boards.FirstOrDefault( board => before.FindBoard( board.Id ) is null ) ?? State.Session.Document.ActiveBoard;
}
