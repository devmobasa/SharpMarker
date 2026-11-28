using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>A button's quarter-screen move, its short slide and its held repeat, all on the owner's clock.</summary>
internal sealed class ZoomPillPan( IZoomPillContext app )
{
    private const double HoldDelayMs = 400;

    private const double RepeatMs = 100;

    private const double SlideMs = 100;

    private const float VisibleFraction = 0.25f;

    private const float TooltipFontSize = 12;

    private const float TooltipPadding = 24;

    private const float TooltipHeight = 28;

    private const string TooltipName = "zoom-pill:pan-tooltip";

    private PanDirection? _held;

    private long? _repeat;

    private FrameSchedule? _slide;

    private long? _expected;

    private SceneId _page;

    private Vector2 _total;

    private Vector2 _applied;

    private readonly TooltipState _tooltip = new( app.Clock );

    private PanDirection? _hover;

    internal bool Active => _held is not null || _slide is not null;

    private long? MotionDeadline => _repeat is { } repeat && (_slide?.Due is not { } due || repeat < due) ? repeat : _slide?.Due;

    internal long? Deadline => MotionDeadline is { } motion && (_tooltip.NextDeadline is not { } tip || motion < tip) ? motion : _tooltip.NextDeadline;

    internal (PanDirection Direction, string Text)? Tooltip => _hover is { } direction && _tooltip.Visible is { } text ? (direction, text) : null;

    internal void Hover( PanDirection? direction )
    {
        _hover = direction;
        _tooltip.Hover( direction?.ToString( ), direction is { } move ? app.UiText.Zoom.Moves[move] : null );
    }

    internal void BuildTooltip( DisplayListBuilder builder, Rect2 anchor )
    {
        if ( Tooltip is not { } tooltip )
        {
            return;
        }

        var width = app.TextLayout.Layout( tooltip.Text, new( FontNames.Sans, TooltipFontSize ), null, app.UiText.Language ).Size.Width;
        var size = new Size2( MathF.Ceiling( width ) + TooltipPadding, TooltipHeight );
        var bounds = Popover.Anchor( anchor, size, app.Size );
        builder.Add( new( new( NodeLayer.Overlay, TooltipName, 0 ), bounds, NodeSpace.Screen, new WidgetVisual( WidgetKinds.Tooltip, tooltip.Text ) ) );
    }

    internal bool CanMove( PanDirection direction ) => app.CanMovePillView( Delta( direction ) );

    internal Outcome Press( PanDirection direction )
    {
        var finished = Stop( );
        if ( !CanMove( direction ) )
        {
            return finished;
        }

        _held = direction;
        _page = app.PanPage;
        _expected = app.Revisions.View;
        _repeat = app.Clock.After( TimeSpan.FromMilliseconds( HoldDelayMs ) );

        return finished.Combine( Move( direction ) );
    }

    internal void Release( )
    {
        _held = null;
        _repeat = null;
        if ( _slide is null )
        {
            app.SettlePillView( );
            _expected = null;
        }
    }

    /// <summary>External view changes retire this move rather than letting a later tick overwrite a command or another page.</summary>
    internal void Synchronize( )
    {
        Hover( _hover );
        if ( !Active || IsCurrent( ) )
        {
            return;
        }

        _held = null;
        _repeat = null;
        _slide = null;
        _expected = null;
        if ( _page == app.PanPage )
        {
            app.SettlePillView( );
        }
    }

    private bool IsCurrent( ) => _page == app.PanPage && _expected == app.Revisions.View && app.PillPanAvailable;

    internal Outcome Tick( long now )
    {
        _tooltip.Tick( now );
        Synchronize( );
        var result = Advance( now );
        if ( _repeat <= now && _held is { } direction )
        {
            if ( !CanMove( direction ) )
            {
                Release( );

                return result;
            }

            result = result
                .Combine( FinishSlide( ) )
                .Combine( Move( direction ) );
            _repeat = app.Clock.After( now, TimeSpan.FromMilliseconds( RepeatMs ) );
        }

        return result;
    }

    internal Outcome Stop( )
    {
        Hover( null );
        Synchronize( );
        _held = null;
        _repeat = null;
        var result = FinishSlide( );
        if ( _expected is not null )
        {
            app.SettlePillView( );
            _expected = null;
        }

        return result;
    }

    private Vector2 Delta( PanDirection direction ) => direction switch
    {
        PanDirection.Left => new( app.Size.Width * VisibleFraction, 0 ),
        PanDirection.Up => new( 0, app.Size.Height * VisibleFraction ),
        PanDirection.Down => new( 0, -app.Size.Height * VisibleFraction ),
        PanDirection.Right => new( -app.Size.Width * VisibleFraction, 0 ),
        _ => throw new ArgumentOutOfRangeException( nameof( direction ) )
    };

    private Outcome Move( PanDirection direction )
    {
        _total = Delta( direction );
        _applied = default;
        _slide = new( app.Clock, app.Clock.Timestamp, FrameSchedule.FrameMs );

        return app.MotionReduced ? FinishSlide( ) : Outcome.Consumed;
    }

    private Outcome Advance( long now )
    {
        if ( _slide is not { } slide || !slide.Reached( now ) )
        {
            return Outcome.Ignored;
        }

        var elapsed = slide.Elapsed( now );
        if ( elapsed >= SlideMs || app.MotionReduced )
        {
            return FinishSlide( );
        }

        var amount = 1 - MathF.Pow( 1 - ( float ) (elapsed / SlideMs), 3 );
        var result = Step( _total * amount );
        slide.WakeAt( FrameSchedule.NextFrame( elapsed, SlideMs ) );

        return result;
    }

    private Outcome FinishSlide( )
    {
        if ( _slide is null )
        {
            return Outcome.Ignored;
        }

        _slide = null;
        var result = Step( _total );
        if ( _held is null )
        {
            app.SettlePillView( );
            _expected = null;
        }

        return result;
    }

    private Outcome Step( Vector2 reached )
    {
        var delta = new Vector2( reached.X - _applied.X, reached.Y - _applied.Y );
        _applied = reached;
        var result = app.MovePillView( delta );
        _expected = app.Revisions.View;

        return result;
    }
}
