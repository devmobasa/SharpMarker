using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Boards;

internal sealed partial class BoardsPanelSurface
{
    private readonly Point2 _panelAnchor;

    private readonly FrameSchedule? _panelOpening;

    private bool _panelSettled;

    public bool IsTransitioning => !_app.MotionReduced && (PanelAmount( ) < 1 || _cardMotion?.Due is not null);

    public void SettleMotion( )
    {
        _panelSettled = true;
        _panelOpening?.WakeAt( null );
        _cardMotion = null;
        _cardMotionAt = _app.Clock.Timestamp;
        _paintKey = null;
    }

    private float PanelAmount( )
    {
        if ( _panelSettled || _app.MotionReduced || _panelOpening is not { } motion )
        {
            return 1;
        }

        var fraction = ( float ) Math.Clamp( motion.Elapsed( _app.Clock.Timestamp ) / ChromeSnapshotSurface.DurationMs, 0, 1 );

        return 1 - MathF.Pow( 1 - fraction, 3 );
    }

    private void TickPanelMotion( long now )
    {
        if ( _panelOpening is not { } motion || !motion.Reached( now ) )
        {
            return;
        }

        var elapsed = motion.Elapsed( now );
        var next = _app.MotionReduced || elapsed >= ChromeSnapshotSurface.DurationMs ? ( double? ) null :
            FrameSchedule.NextFrame( elapsed, ChromeSnapshotSurface.DurationMs );
        motion.WakeAt( next );
    }

    private const float DragWidth = 144;

    private const float DragHeight = 96;

    private const float DragPointerOffset = 16;

    private const float DragChipHeight = 24;

    private readonly Dictionary<SceneId, Rect2> _cardPositions = [];

    private Dictionary<SceneId, Rect2> _cardFrom = [];

    private FrameSchedule? _cardMotion;

    private long _cardMotionAt;

    private void StartCardMotion( )
    {
        _cardFrom = new( _cardPositions );
        _cardMotionAt = _app.Clock.Timestamp;
        _cardMotion = _app.MotionReduced ? null : new( _app.Clock, _cardMotionAt, FrameSchedule.FrameMs );
    }

    private void TickCardMotion( long now )
    {
        if ( _cardMotion is not { } motion || !motion.Reached( now ) )
        {
            return;
        }

        _cardMotionAt = now;
        var elapsed = motion.Elapsed( now );
        if ( _app.MotionReduced || elapsed >= PanelMotion.CardMotionMs )
        {
            _cardMotion = null;

            return;
        }

        motion.WakeAt( FrameSchedule.NextFrame( elapsed, PanelMotion.CardMotionMs ) );
    }

    private Rect2 MovingCard( SceneId page, int item, Rect2 target )
    {
        if ( DragDrop is { Target.Pages: true, Edge: not 0 } drop )
        {
            var boundary = drop.Target.Item + (drop.Edge > 0 ? 1 : 0);
            target = PanelMotion.ShiftCard( target, PanelMotion.DropGapShift( item, boundary ), 0 );
        }

        if ( !_app.MotionReduced && _cardMotion is { } motion && _cardFrom.TryGetValue( page, out var before ) )
        {
            var amount = ( float ) Math.Clamp( motion.Elapsed( _cardMotionAt ) / PanelMotion.CardMotionMs, 0, 1 );
            amount = 1 - MathF.Pow( 1 - amount, 3 );
            target = PanelMotion.ShiftCard( target, (before.Left - target.Left) * (1 - amount), (before.Top - target.Top) * (1 - amount) );
        }

        _cardPositions[page] = target;

        return target;
    }

    private void DragPicture( DisplayListBuilder builder )
    {
        if ( _drag is not PanelDrag.Dragging { Item.Page: { } page } dragging )
        {
            return;
        }

        var left = Math.Clamp( dragging.Point.X + DragPointerOffset, Layout.Bounds.Left, Math.Max( Layout.Bounds.Left, Layout.Bounds.Right - DragWidth ) );
        var top = Math.Clamp( dragging.Point.Y + DragPointerOffset, Layout.Bounds.Top, Math.Max( Layout.Bounds.Top, Layout.Bounds.Bottom - DragHeight ) );
        var picture = new Rect2( left, top, left + DragWidth, top + DragHeight - DragChipHeight );
        builder.Add( new( new( NodeLayer.Chrome, PanelMotion.DragPictureOwner, 0 ), picture, NodeSpace.Screen,
            new SceneThumbnailVisual( page, _app.Document.BackdropOf( page ), _app.Size ) ) );

        var chip = new Rect2( left, picture.Bottom, left + DragWidth, top + DragHeight );
        builder.Add( new( new( NodeLayer.Chrome, PanelMotion.DragChipOwner, 0 ), chip, NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.PageCard, _app.UiText.Boards.DragAction( dragging.Drop?.Copy ?? _app.AltHeld ) ) ) );
    }
}

/// <summary>How long cards take to move, how far they part at a drop, and the owners of the dragged picture's nodes.</summary>
file static class PanelMotion
{
    internal const double CardMotionMs = 150;

    internal const float DropGap = 8;

    internal const string DragPictureOwner = "boards:drag-picture";

    internal const string DragChipOwner = "boards:drag-chip";

    /// <summary>The two cards beside the drop point part to show where the page lands; the others stay where they are.</summary>
    internal static float DropGapShift( int item, int boundary )
    {
        if ( item == boundary - 1 )
        {
            return -DropGap;
        }

        return item == boundary ? DropGap : 0;
    }

    internal static Rect2 ShiftCard( Rect2 card, float x, float y ) => new( card.Left + x, card.Top + y, card.Right + x, card.Bottom + y );
}
