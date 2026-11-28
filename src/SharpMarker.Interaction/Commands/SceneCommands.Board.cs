using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// Moving a board, as Wayscriber's Space+drag: a page on a board moves with the pointer at any zoom, and each page keeps where it was
/// moved to in the session, so it is there again after a restart and in a copy saved with Save As. The live desktop and picture pages stay
/// over what they annotate.
/// </summary>
internal sealed partial class SceneCommands
{
    /// <summary>A board moves while <c>boards.panEnabled</c> allows it; the live desktop and picture pages never do.</summary>
    internal bool BoardMovable => State.Config.Boards.PanEnabled && State.Backdrop.Board is not null;

    /// <summary>
    /// Where a page of this session shows from: the shown one where it stands now, another board where it was last moved to. With panning
    /// off every page shows from its start; where pages were moved is kept for when it is on again.
    /// </summary>
    internal Vector2 OffsetOf( Scene scene ) => !State.Config.Boards.PanEnabled || State.Session.Document.BackdropOf( scene )
            .Board is null ? default :
        scene.Id == State.Scene.Id ? State.Viewport.Offset : State.Session.PageOffsets.GetValueOrDefault( scene.Id );

    /// <summary>Shows the shown page where it was last moved to; any page but a board's shows from its start.</summary>
    internal Outcome SyncBoardOffset( )
    {
        var touch = _owner.TouchInput.EndForViewCommand( );
        var offset = BoardMovable && State.Session.PageOffsets.TryGetValue( State.Scene.Id, out var kept ) ? kept : default;
        if ( State.Viewport.Offset != offset )
        {
            State.Viewport = State.Viewport with { Offset = offset };
        }

        return touch;
    }

    /// <summary>Moves the shown board with the pointer; where it ends is kept once the move is over, in <see cref="SettleBoard"/>.</summary>
    internal Outcome MoveBoard( Vector2 delta )
    {
        if ( !BoardMovable )
        {
            return Outcome.Ignored;
        }

        var touch = _owner.TouchInput.EndForViewCommand( );
        _owner.ChangeView( State.Viewport.MoveBoard( delta ) );

        return touch.Combine( Outcome.Consumed );
    }

    /// <summary>
    /// Keeps where the shown page was moved to in the session once a move ends, and forgets a page back at its start. A page that cannot
    /// move, such as one on the live desktop, keeps what it had, for when it is a board's again. Nothing is published when nothing changed,
    /// so a pan or a click costs nothing here.
    /// </summary>
    internal void SettleBoard( )
    {
        if ( !BoardMovable )
        {
            return;
        }

        var id = State.Scene.Id;
        var offset = State.Viewport.Offset;
        var offsets = State.Session.PageOffsets;
        var kept = offsets.TryGetValue( id, out var stored ) ? stored : default;
        if ( kept == offset )
        {
            return;
        }

        _owner.Publisher.Publish( State.Session with { PageOffsets = offset == default ? offsets.Remove( id ) : offsets.SetItem( id, offset ) } );
    }

    private Outcome ResetBoard( )
    {
        _owner.ChangeView( State.Viewport with { Offset = default } );
        SettleBoard( );
        State.Notices.Tell( _owner.UiText.SceneNotices.CanvasPositionReset );

        return Outcome.Consumed;
    }
}
