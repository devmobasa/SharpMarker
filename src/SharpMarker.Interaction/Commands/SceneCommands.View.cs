using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class SceneCommands
{
    /// <summary>Back to 100%: a gesture in progress ends first, as for every view command, including the freezes.</summary>
    internal Outcome ResetZoom( )
    {
        var before = EndViewportCapture( );

        return before.Combine( LeaveZoom( ) );
    }

    private Outcome ResetCanvasPosition( )
    {
        var before = EndViewportCapture( );

        return before.Combine( ResetBoard( ) );
    }

    private Outcome ToggleZoomLock( )
    {
        var before = EndViewportCapture( );
        State.Viewport = State.Viewport with { Locked = !State.Viewport.Locked };

        return before.Combine( Outcome.Consumed );
    }

    private Outcome RefreshZoomCapture( )
    {
        if ( _owner.Publisher.Question is not null )
        {
            State.Notices.Tell( _owner.UiText.Capture.QuestionFinishFirst );

            return Outcome.Consumed;
        }

        var before = EndViewportCapture( );

        return before.Combine( RequestZoomCapture( ) );
    }

    internal Outcome? RefuseSceneChangeDuringQuestion( )
    {
        if ( _owner.Publisher.Question is null )
        {
            return null;
        }

        var reason = new CommandRefusalNotice( static text => text.Capture.QuestionFinishFirst );
        State.Notices.Tell( reason.Format( _owner.UiText ) );

        return Outcome.Refused( reason );
    }

    /// <summary>Zooms in or out by one step about <paramref name="anchor"/>.</summary>
    private Outcome ZoomBy( float factor, Point2 anchor )
    {
        var before = EndViewportCapture( );

        return before.Combine( ApplyZoom( State.Viewport.ZoomAt( factor, anchor ) ) );
    }

    private Outcome EndViewportCapture( ) => _owner.TouchInput
        .EndForViewCommand( )
        .Combine( Router.CancelCapture( "Viewport command" ) );

    /// <summary>Chooses an exact quick zoom through the same freeze and reset path as the zoom buttons.</summary>
    internal Outcome ZoomTo( float level, Point2 anchor )
    {
        var before = EndViewportCapture( );
        var command = level > State.Viewport.Zoom ? CommandNames.ZoomIn : CommandNames.ZoomOut;
        if ( level <= 1 )
        {
            command = CommandNames.ResetZoom;
        }

        if ( !_owner.Availability( command, null, _owner.UiText ).Available )
        {
            return before.Combine( Outcome.Consumed );
        }

        if ( level <= 1 )
        {
            return before.Combine( LeaveZoom( ) );
        }

        return before.Combine( ApplyZoom( State.Viewport.ZoomAt( level / State.Viewport.Zoom, anchor ) ) );
    }

    /// <summary>Buttons and exact levels share reset, existing frozen pixels and the first zoom's desktop capture.</summary>
    private Outcome ApplyZoom( Viewport zoomed )
    {
        if ( zoomed.Zoom == 1 )
        {
            return LeaveZoom( );
        }

        var activate = State.Viewport.Zoom == 1;
        var frozen = State.Viewport.Frozen;
        State.Freeze.RememberZoom( State.Viewport );
        _owner.ChangeView( zoomed );

        return activate && frozen is null && State.Backdrop.IsLive ? RequestZoomCapture( ) : Outcome.Consumed;
    }

    /// <summary>
    /// Opens the board a launch starts on, by its id: a board of the session, a built-in board, brought back if it is missing, or a board made
    /// from the template with that id. The live desktop's board, landed on as Ctrl+Shift+T lands there, is the start for "overlay" and, with a
    /// notice, for an id that names none of these.
    /// </summary>
    internal Outcome ApplyStart( string id )
    {
        if ( RefuseSceneChangeDuringQuestion( ) is { } refusal )
        {
            return refusal;
        }

        var board = new BoardId( id );
        if ( board != BoardId.Overlay && (State.Session.Document.FindBoard( board ) is not null || BoardTemplates.BuiltIns.Any( item => item.Id == board )) )
        {
            return SwitchBoard( board );
        }

        if ( ConfiguredBoards.Made( State.Config.Boards, id ) is { } template )
        {
            return ManageBoards( CommandNames.NewBoard, template );
        }

        if ( board != BoardId.Overlay )
        {
            State.Notices.Tell( _owner.UiText.SceneNotices.NoBoardShowingTheLiveDesktop( id ) );
        }

        return GoToOverlay( );
    }

    internal Outcome RequestBackgroundForWheel( Viewport before )
    {
        State.Freeze.RememberZoom( before );

        return State.Backdrop.IsLive && State.Viewport.Frozen is null ? RequestZoomCapture( ) : Outcome.Consumed;
    }

    /// <summary>Captures once and holds the freeze at any zoom, or returns any existing freeze to the live desktop.</summary>
    /// <param name="everyMonitor">
    /// Freeze screen freezes every monitor taking part; Freeze this monitor freezes only the toolbar's and leaves the others live. On one
    /// monitor they are the same.
    /// </param>
    private Outcome ToggleFreeze( bool everyMonitor )
    {
        var touch = _owner.TouchInput.EndForViewCommand( );
        if ( State.Freeze.Capturing || State.Operations.IsBusy( OperationSlot.RedactionFreeze ) )
        {
            return touch.Combine( Outcome.Consumed );
        }

        var frozen = State.Viewport.Frozen is not null;
        var before = touch.Combine( Router.CancelCapture( "Freeze toggled" ) );
        if ( frozen )
        {
            return before.Combine( GoLive( ) );
        }

        State.Freeze.Hold( oneMonitor: !everyMonitor && State.ViewCount > 1 );

        return before.Combine( RequestZoomCapture( ) );
    }

    /// <param name="verified">Only verified pixels will do: the region picker crops screenshots and image objects from them.</param>
    internal Outcome RequestZoomCapture( bool verified = false, bool forTouchGesture = false )
    {
        var before = forTouchGesture ? Outcome.Ignored : EndViewportCapture( );
        var admission = State.Operations.Admit( OperationSlot.ZoomFreeze, _owner.UiText.Operations );
        State.Freeze.Clear( );

        // Freeze screen across several monitors freezes every one of them; Freeze this monitor and a zoom only the toolbar's.
        var capture = new CaptureBackground( admission.Id, State.Scene.Id )
        {
            RequireVerified = State.Freeze.HeldByUser || verified,
            EveryMonitor = State is { Freeze: { HeldByUser: true, OfOneMonitor: false }, ViewCount: > 1 }
        };

        var outcome = new Outcome( true, [new ClearFrozenAsset( ), .. admission.Canceled.Select( id => ( Effect ) new CancelOperation( id ) ), capture] );

        return before.Combine( outcome );
    }

    /// <param name="arrived">
    /// The monitor the toolbar has just moved to, whose place a freeze of every monitor follows; none for a resize, which ends any freeze.
    /// </param>
    internal Outcome ResizeViewport( Size2 size, Vector2? surfaceOffset = null, MonitorPlace? arrived = null )
    {
        var touch = _owner.TouchInput.EndForViewCommand( );
        var kept = FreezeAfterMove( arrived );
        var outcome = Router.CancelCapture( "Viewport resized" ).Combine( touch );
        if ( kept is null )
        {
            State.Freeze.EndUserHold( );
            outcome = outcome.Combine( Outcome.With( new ClearFrozenAsset( ) ) );
        }
        else if ( kept.Asset != State.Viewport.Frozen?.Asset )
        {
            outcome = outcome.Combine( Outcome.With( new SwitchFrozenDesktop( kept.Asset ) ) );
        }

        State.Viewport = new( size ) { SurfaceOffset = surfaceOffset ?? State.Viewport.SurfaceOffset, Frozen = kept };
        outcome = outcome.Combine( SyncBoardOffset( ) );
        _owner.Toolbar.Refresh( );
        foreach ( var surface in State.Surfaces.Items )
        {
            surface.Reflow( );
        }

        foreach ( var id in State.Freeze.CancelCapture( ) )
        {
            outcome = outcome.Combine( Outcome.With( new CancelOperation( id ) ) );
        }

        // A redaction's freeze under way read the desktop as it stood, perhaps on a monitor that has just gone: its edits fall back to
        // Secure rather than blur pixels that no longer lie beneath them.
        return outcome.Combine( _owner.Redactions.Fail( ) );
    }

    /// <summary>
    /// A freeze of every monitor follows the toolbar to the monitor it has moved to: that monitor's own tile becomes the frozen desktop, one
    /// showing a board among them, so a region picked there is cropped from its own pixels. A zoom ends, as it magnified the monitor left. A
    /// monitor with no tile that fits it, one that joined or changed since, ends the freeze rather than lend it another monitor's pixels.
    /// </summary>
    private FrozenBackground? FreezeAfterMove( MonitorPlace? arrived ) =>
        arrived is { } place && State.Viewport.Frozen is { Tiles.IsEmpty: false } frozen ? frozen.MovedTo( place ) : null;
}
