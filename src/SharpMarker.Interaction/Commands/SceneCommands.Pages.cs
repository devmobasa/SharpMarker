using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Find;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class SceneCommands
{
    private Outcome ToggleSceneList( ) => State.Surfaces.Remove( BoardsPanelSurface.SurfaceId ) ? Outcome.Consumed : OpenBoardsPanel( null );

    /// <summary>Asks for a page's new name, the shown page's or the one a value names; a name given as the value renames the shown page.</summary>
    private Outcome RenameScene( string name, object? value )
    {
        if ( value is string )
        {
            return ChangePage( name, value );
        }

        var page = value as SceneId? ?? State.Scene.Id;
        var present = State.Session.Document.Scenes.FirstOrDefault( scene => scene.Id == page )?.Name ?? "";
        var hints = _owner.UiText.SceneNotices;
        var hint = value is SceneId ? hints.NameThePageEnterSavesEscapeCancels : hints.EnterANameEnterSavesEscapeCancels;

        return _owner.Chrome.OpenPrompt( "rename", new( _owner.UiText.Prompt.PageNameLabel, hint, present ) { Required = true },
            text => value is SceneId ? Change( name, page, session => DocumentEdits.Rename( session, page, text ) ) : RenameScene( text ) );
    }

    /// <summary>
    /// Goes to the previous or next page of the board, or adds, duplicates, renames, orders, deletes or restores a page: the shown one, or
    /// the boards panel's page a value names.
    /// </summary>
    private Outcome ChangePage( string name, object? value )
    {
        // A page of the boards panel, given as the value, changes as a board change does, leaving the shown page alone where it can.
        if ( value is SceneId or PageShift &&
             name is CommandNames.DuplicateScene or CommandNames.DeleteScene or CommandNames.MoveSceneEarlier or CommandNames.MoveSceneLater )
        {
            return ManageBoards( name, value );
        }

        if ( !AdmitPageChange( name, value ) )
        {
            return Outcome.Consumed;
        }

        var switches = name is CommandNames.PreviousScene
            or CommandNames.NextScene
            or CommandNames.NewScene
            or CommandNames.DuplicateScene
            or CommandNames.DeleteScene
            or CommandNames.RestoreDeletedScene;

        var preparation = switches ? FinishForSceneChange( ) : Outcome.Ignored;

        // Pages are scoped to their board: previous and next stay on it.
        var pages = State
            .Session.Document.PagesOf( State.Scene.Board )
            .ToList( );

        var index = pages.IndexOf( State.Scene );
        if ( name is CommandNames.PreviousScene or CommandNames.NextScene )
        {
            return preparation.Combine( SwitchScene( pages[index + (name == CommandNames.NextScene ? 1 : -1)].Id ) );
        }

        var result = PageEdit( name, value, State.Session );

        if ( result.Success )
        {
            var oldName = State.Scene.Name;
            var board = State.Session.Document.ActiveBoard;
            var intent = name is CommandNames.NewScene or CommandNames.DuplicateScene ? PublicationIntent.AdmittedContent : PublicationIntent.Edit;
            if ( !_owner.Publisher.Publish( result.Value, intent ) )
            {
                return preparation.Combine( Outcome.Consumed );
            }

            Arrived( board );
            if ( name == CommandNames.DeleteScene )
            {
                OfferPageUndo( oldName );
            }

            return preparation.Combine( switches ? RefreshForScene( ) : Outcome.Consumed );
        }

        return preparation.Combine( RefuseEdit( result.Refusal ) );
    }

    private Outcome RefuseEdit( EditRefusal? refusal )
    {
        if ( refusal == EditRefusal.InvalidName )
        {
            var reason = new CommandRefusalNotice( static text => text.Prompt.NameLengthLimit );
            _owner.Publisher.Refuse( reason.Format( _owner.UiText ) );

            return Outcome.Refused( reason );
        }

        _owner.Publisher.TellRefusal( refusal );

        return Outcome.Consumed;
    }

    private EditResult<Session> PageEdit( string name, object? value, Session session ) => name switch
    {
        CommandNames.NewScene => value is BoardId board ? DocumentEdits.Create( session, board ) : DocumentEdits.Create( session ),
        CommandNames.DuplicateScene => DocumentEdits.Duplicate( session, session.Document.ActiveScene ),
        CommandNames.RenameScene => DocumentEdits.Rename( session, session.Document.ActiveScene, ( string ) value! ),
        CommandNames.MoveSceneEarlier => DocumentEdits.Reorder( session, session.Document.ActiveScene, -1 ),
        CommandNames.MoveSceneLater => DocumentEdits.Reorder( session, session.Document.ActiveScene, 1 ),
        CommandNames.DeleteScene => DocumentEdits.Delete( session, session.Document.ActiveScene, State.Clock.UtcNow ),
        CommandNames.RestoreDeletedScene => DocumentEdits.Restore( session, State.Kinds, State.Config.Boards.MaxCount ),
        _ => new EditResult<Session>( session, EditRefusal.InvalidValue )
    };

    private bool AdmitPageChange( string name, object? value )
    {
        if ( name is not (CommandNames.NewScene or CommandNames.DuplicateScene) )
        {
            return true;
        }

        var before = _owner.Text.PreparedSession( );
        var trial = PageEdit( name, value, before );
        if ( !trial.Success )
        {
            _owner.Publisher.TellRefusal( trial.Refusal );

            return false;
        }

        return _owner.Publisher.AdmitPublication( trial.Value, PublicationIntent.NewContent, before );
    }

    /// <summary>
    /// Opens the boards and pages panel, on a page or board of the board peek, else on the page shown. Opening it keeps and finishes the text being
    /// typed, as the panel takes the keys and what it does may leave the page.
    /// </summary>
    internal Outcome OpenBoardsPanel( BoardPeekSurface.PeekItem? focus )
    {
        var finished = _owner.Text.FinishText( keep: true, exit: false );

        // A panel still closing gives way to the one opening.
        State.Surfaces.Remove( ChromeSnapshotSurface.SurfaceId );
        var origin = PanelOrigin( );

        return finished.Combine( _owner.Chrome.OpenContextSurface( new BoardsPanelSurface( _owner.BoardsPanel, focus?.Board, focus?.Page, origin ) ) );
    }

    /// <summary>
    /// Peek at boards: held on <paramref name="key"/>, the strip shows once the key has been held a moment and a tap opens the boards and pages
    /// panel; without a key, as from the palette, the strip shows at once and stays. Like the panel, it keeps and finishes the text being typed.
    /// An output too small for the strip opens the panel at once.
    /// </summary>
    internal Outcome PeekBoards( KeyCode? key )
    {
        if ( !BoardPeekLayout.Fits( State.Viewport.Size ) )
        {
            return OpenBoardsPanel( null );
        }

        var finished = _owner.Text.FinishText( keep: true, exit: false );

        return finished.Combine( _owner.Chrome.OpenContextSurface( new BoardPeekSurface( _owner.BoardsPanel, key ) ) );
    }

    /// <param name="toolbarArrives">
    /// The toolbar arrives at a monitor that already shows this page: no page transition plays over it, and a freeze of every monitor stays,
    /// for the move that follows to hand it that monitor's tile.
    /// </param>
    internal Outcome SwitchScene( SceneId id, Rect2? card = null, bool toolbarArrives = false )
    {
        if ( RefuseSceneChangeDuringQuestion( ) is { } refusal )
        {
            return refusal;
        }

        var touch = _owner.TouchInput.EndForViewCommand( );

        if ( id == State.Scene.Id )
        {
            return touch.Combine( Outcome.Consumed );
        }

        if ( !State.Session.Document.Scenes.Any( scene => scene.Id == id ) )
        {
            return touch.Combine( Outcome.Ignored );
        }

        var result = touch.Combine( FinishForSceneChange( ) );
        var snapshot = SnapshotBeforeSwitch( ) with { Card = card };
        var board = State.Session.Document.ActiveBoard;
        _owner.Publisher.Publish( State.Session with { Document = State.Session.Document.Activate( id ) } );
        Arrived( board );

        var outcome = result.Combine( RefreshForScene( keepFreezeOfEveryMonitor: toolbarArrives ) );
        if ( toolbarArrives )
        {
            State.Surfaces.Remove( PageTransitionSurface.SurfaceId );
        }
        else
        {
            AnimateSwitch( snapshot );
        }

        return outcome;
    }

    /// <summary>
    /// After the shown page may have moved from <paramref name="board"/>, as it was then, to another board, or the colour that board asks the
    /// pen for may have been changed: gives the pen the colour the board now shown asks for, as
    /// Wayscriber does. From a board that keeps the user's colour to one with a colour of its own, the user's colour is kept and the board's
    /// given; on to another board with its own, that one's is given; back to a board that keeps the user's colour, the kept one, if any, is
    /// given back. A colour the user picks on a board with its own lasts while it is shown.
    /// </summary>
    internal void Arrived( Board board )
    {
        var shown = State.Session.Document.ActiveBoard;
        if ( shown.Id == board.Id && shown.Pen.For( shown.Look ) == board.Pen.For( board.Look ) )
        {
            // A change that leaves the colour the board asks for, such as its paper, leaves a colour the user picked on it alone.
            return;
        }

        var own = shown.Pen.For( shown.Look );
        var before = board.Pen.For( board.Look ) is not null;
        if ( own is { } color )
        {
            if ( !before )
            {
                State.PenBeforeBoards = State.Session.Tools.StyleFor( Tool.Pen ).Stroke;
            }

            _owner.Styles.GiveBoardPen( color );
        }
        else if ( before && State.PenBeforeBoards is { } kept )
        {
            State.PenBeforeBoards = null;
            _owner.Styles.GiveBoardPen( kept );
        }
    }

    /// <summary>The session with <paramref name="id"/> shown, a missing built-in board brought back first, or why it cannot be.</summary>
    private EditResult<Session> Switched( BoardId id )
    {
        var made = BoardTemplates.BuiltIns.Any( item => item.Id == id )
            ? BoardEdits.WithBuiltIn( State.Session, id, State.Config.Boards.MaxCount )
            : new( State.Session );

        return made.Success ? BoardEdits.Switch( made.Value, id ) : made;
    }

    /// <summary>Whether showing <paramref name="id"/> is refused, as the notice then says; nothing else changes.</summary>
    private bool Refused( BoardId id )
    {
        var refusal = State.Session.Document.ActiveBoard.Id == id
            ? null
            : Switched( id ).Refusal;

        if ( refusal is not null )
        {
            _owner.Publisher.TellRefusal( refusal );
        }

        return refusal is not null;
    }

    /// <summary>
    /// Shows a board at its active page; a board without pages gets its first, and a built-in board that is missing comes back. Nothing
    /// changes when the document is full.
    /// </summary>
    internal Outcome SwitchBoard( BoardId id )
    {
        var touch = _owner.TouchInput.EndForViewCommand( );

        var board = State.Session.Document.ActiveBoard;
        if ( board.Id == id )
        {
            return touch.Combine( Outcome.Consumed );
        }

        // Tried first, so a refused switch changes nothing; made again once a draft is finished, so that it keeps what finishing committed.
        // Touch has already settled; a refused switch still leaves ordinary strokes and text alone.
        if ( Refused( id ) )
        {
            return touch.Combine( Outcome.Consumed );
        }

        var preparation = touch.Combine( FinishForSceneChange( ) );
        var snapshot = SnapshotBeforeSwitch( );
        var result = Switched( id );
        if ( !result.Success )
        {
            _owner.Publisher.TellRefusal( result.Refusal );

            return preparation.Combine( Outcome.Consumed );
        }

        _owner.Publisher.Publish( result.Value );
        Arrived( board );

        var outcome = preparation.Combine( RefreshForScene( ) );
        AnimateSwitch( snapshot );

        return outcome;
    }

    internal Outcome FinishForSceneChange( bool keepExistingText = false )
    {
        State.Surfaces.Find<ZoomPillSurface>( )?.SettleMotion( );
        var touch = EndViewportCapture( );
        State.Surfaces.Items
            .OfType<FindTextSurface>( )
            .FirstOrDefault( )
            ?.SettleMotion( );

        var keepText = keepExistingText || _owner.Text.Active?.IsExisting != true;
        var result = touch.Combine( _owner.EndInProgress( InProgress.All, "Scene changed", keepText ) );

        // The boards panel stays open over a page change it or anything else makes; adopting another session closes it.
        var closing = State.Surfaces.Items.Where( surface =>
            !InteractionRuntime.Permanent( surface ) && surface is not (ExportProgressSurface or BoardsPanelSurface or FindTextSurface) );

        foreach ( var surface in closing.ToArray( ) )
        {
            State.Surfaces.Remove( surface.Id );
        }

        result = result.Combine( _owner.Toolbar.Handle( new InteractionCanceled( State.Clock.Timestamp, _owner.UiText.SceneNotices.SceneChanged ) ) );
        _owner.Publisher.Select( [] );

        return result;
    }

    /// <param name="keepFreezeOfEveryMonitor">The toolbar arrives at a monitor showing this page, and a freeze of every monitor goes with it.</param>
    internal Outcome RefreshForScene( bool keepFreezeOfEveryMonitor = false )
    {
        var touch = EndViewportCapture( );
        if ( keepFreezeOfEveryMonitor && State.Viewport.Frozen is { Tiles.IsEmpty: false } )
        {
            touch = touch.Combine( SyncBoardOffset( ) );

            return touch.Combine( Outcome.Consumed );
        }

        // Ending a user-held freeze also ends its magnification; otherwise the new scene would immediately capture again.
        if ( State.Freeze.HeldByUser )
        {
            _owner.ChangeView( State.Viewport.Reset( ) );
        }

        var canceled = State.Freeze.End( );
        var result = new Outcome( true, [new ClearFrozenAsset( ), .. canceled.Select( id => ( Effect ) new CancelOperation( id ) )] );
        result = touch
            .Combine( result )
            .Combine( SyncBoardOffset( ) );

        return State.Viewport.Zoom > 1 && State.Backdrop.IsLive ? result.Combine( RequestZoomCapture( ) ) : result;
    }

    internal Outcome RenameScene( string text )
    {
        var result = DocumentEdits.Rename( State.Session, State.Scene.Id, text );
        if ( result.Success )
        {
            _owner.Publisher.Publish( result.Value );
        }

        return Outcome.Consumed;
    }

    /// <summary>Opens the board editor on the shown board or the one a value names; an edited board given as the value is kept.</summary>
    internal Outcome EditBoard( object? value )
    {
        if ( value is Board )
        {
            return ManageBoards( CommandNames.EditBoard, value );
        }

        return _owner.Chrome.OpenBoardEditor( value as BoardId? );
    }

    /// <summary>Asks for a board's new name, the shown board's or the one a value names; a name given as the value renames the shown board.</summary>
    private Outcome RenameBoard( object? value )
    {
        if ( value is string )
        {
            return ManageBoards( CommandNames.RenameBoard, value );
        }

        var board = value as BoardId? ?? State.Session.Document.ActiveBoard.Id;
        var present = State.Session.Document.FindBoard( board )?.Name ?? "";
        var hint = _owner.UiText.SceneNotices.NameTheBoardEnterSavesEscapeCancels;

        return _owner.Chrome.OpenPrompt( ProtocolNames.RenameBoard, new( _owner.UiText.Prompt.BoardNameLabel, hint, present ) { Required = true },
            text => Change( CommandNames.RenameBoard, board, session => BoardEdits.Rename( session, board, text ) ) );
    }

    /// <summary>
    /// Opens the board a command names. Whiteboard's and Blackboard's keys go to their board, or, pressed on it, back to the board before;
    /// Ctrl+Shift+T goes to the live desktop; a slot, the previous or next board, or a board chosen in a menu opens that board.
    /// </summary>
    private Outcome GoToBoard( string name, object? value )
    {
        var touch = _owner.TouchInput.EndForViewCommand( );

        if ( SlotToMake( name ) is { } slot )
        {
            return touch.Combine( Change( CommandNames.NewBoard, null, session => MadeUpTo( session, slot ) ) );
        }

        if ( Target( name, value ) is not { } target )
        {
            return touch.Combine( Outcome.Consumed );
        }

        // A refused switch leaves the stroke being drawn and the text being typed alone.
        if ( Refused( target ) )
        {
            return touch.Combine( Outcome.Consumed );
        }

        var before = _owner.EndInProgress( InProgress.Text | InProgress.Capture, "Board changed" );

        return touch
            .Combine( before )
            .Combine( name == CommandNames.ReturnToTransparent ? GoToOverlay( ) : SwitchBoard( target ) );
    }

    /// <summary>
    /// Always lands on the live desktop: any freeze ends, pending or held, even on Overlay, with a redaction still waiting for one kept as
    /// Secure, and Overlay's page is shown.
    /// </summary>
    private Outcome GoToOverlay( )
    {
        var touch = EndViewportCapture( );

        var pending = _owner.Redactions.Fail( deliberate: true );
        var frozen = State.Viewport.Frozen is not null ||
                     State.Freeze.HeldByUser ||
                     State.Viewport.Zoom != 1 ||
                     State.Freeze.Capturing;

        return touch
            .Combine( pending )
            .Combine( frozen ? GoLive( ) : Outcome.Consumed )
            .Combine( SwitchBoard( BoardId.Overlay ) );
    }

    /// <summary>
    /// Back to the live desktop: the freeze ends, and with it the zoom that needs one. Blur and pixelate redactions show their
    /// placeholder until the next freeze.
    /// </summary>
    internal Outcome GoLive( )
    {
        var touch = EndViewportCapture( );
        State.Freeze.EndUserHold( );
        var selection = _owner.RegionPicking.Picking ? _owner.RegionPicking.End( "" ) : Outcome.Ignored;
        var canceled = State.Freeze.CancelCapture( );
        _owner.ChangeView( State.Viewport.Reset( ) );
        var notices = _owner.UiText.SceneNotices;
        State.Notices.Tell( State.Freeze.IsHeld( FreezeHolders.Blur ) ? notices.BackToLiveScreenBlursWait : notices.BackToTheLiveScreen );

        var outcome = new Outcome( true, [new ClearFrozenAsset( ), .. canceled.Select( id => ( Effect ) new CancelOperation( id ) )] );

        return touch
            .Combine( selection )
            .Combine( outcome );
    }

    /// <summary>Back at 100%, a user-held freeze or one a blur still needs stays; any other ends with the zoom.</summary>
    private Outcome LeaveZoom( )
    {
        var canceled = State
            .Freeze.CancelCapture( )
            .Select( id => ( Effect ) new CancelOperation( id ) );

        var keepsFreeze = State.Freeze.IsHeld( FreezeHolders.User | FreezeHolders.Blur );
        var kept = keepsFreeze ? State.Viewport.Frozen : null;
        if ( kept is null )
        {
            State.Freeze.EndUserHold( );
        }

        _owner.ChangeView( State.Viewport.Reset( ) with { Frozen = kept } );

        return kept is null ? new( true, [new ClearFrozenAsset( ), .. canceled] ) : new( true, [.. canceled] );
    }
}
