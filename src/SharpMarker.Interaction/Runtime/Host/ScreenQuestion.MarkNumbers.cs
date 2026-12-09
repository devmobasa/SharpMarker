using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class ScreenQuestion
{
    private const string BadgeTooltipName = "screen_question:badge-tooltip";

    private const float BadgeTooltipFontSize = 12;

    private const float BadgeTooltipPadding = 24;

    private const float BadgeTooltipHeight = 28;

    private readonly record struct BadgeHoverNodes( DisplayNode Badge, DisplayNode Tooltip );

    private DisplayNode? _markNumbers;

    private (QuestionMarksVisual Layout, UiText Text, BadgeHoverNodes[] Nodes)? _badgeHoverNodes;

    private (int Index, long StackVersion)? _badgeHover;

    private bool ShowsMarkNumbers => _owner.State.Config.Daemon.ShowQuestionMarkNumbers;

    private int? HoveredBadgeIndex =>
        _badgeHover is { } hover && hover.StackVersion == _owner.State.Surfaces.Version ? hover.Index : null;

    private QuestionMarksVisual? MarkNumbers( )
    {
        var state = _owner.State;
        if ( _stage is not QuestionStage.Marking marking ||
             state.Viewport.Frozen is not { Verified: true } || state.Scene.Shapes.IsEmpty )
        {
            _markNumbers = null;
            HoverBadge( null );

            return null;
        }

        var document = state.Session.Document;
        if ( _markNumbers?.Payload is QuestionMarksVisual current && ReferenceEquals( current.Scene, state.Scene ) &&
             current.Assets == document.Assets && current.View == state.Viewport && current.Region == marking.Region )
        {
            return current;
        }

        var marks = QuestionMarksVisual.Create( state.Scene, document.Assets, DrawingOrder( ), state.Viewport, marking.Region,
            state.Kinds, state.ShapeContext );
        _markNumbers = marks is null ? null : new( new( NodeLayer.Presentation, Surface.Value, 0 ), default, NodeSpace.Screen, marks );
        HoverBadge( null );

        return marks;
    }

    private QuestionMarksVisual? PaintedBadgeLayout =>
        CanTargetMark && ShowsMarkNumbers ? _markNumbers?.Payload as QuestionMarksVisual : null;

    private ShapeId? BadgeAt( Point2 point )
    {
        if ( PaintedBadgeLayout is { } layout && BadgeIndexAt( layout, point ) is { } index )
        {
            return layout.Marks[layout.Badges[index].Number - 1].Shape.Id;
        }

        return null;
    }

    private int? BadgeIndexAt( QuestionMarksVisual layout, Point2 point )
    {
        var transform = layout.ToScreen;
        var pixels = new Point2( (point.X - transform.Dx) / transform.M11, (point.Y - transform.Dy) / transform.M22 );

        // The enlarged plate is painted above its neighbours. Keep its edge clickable while it is hovered.
        if ( HoveredBadgeIndex is { } hovered && BadgeContains( QuestionMarksVisual.HoverBounds( layout.Badges[hovered].Bounds ), pixels ) )
        {
            return hovered;
        }

        for ( var index = 0; index < layout.Badges.Count; index++ )
        {
            if ( BadgeContains( layout.Badges[index].Bounds, pixels ) )
            {
                return index;
            }
        }

        return null;
    }

    private static bool BadgeContains( Rect2 badge, Point2 point )
    {
        if ( !badge.Contains( point ) )
        {
            return false;
        }

        var radius = MathF.Min( badge.Width, badge.Height ) / 2;
        var centerX = Math.Clamp( point.X, badge.Left + radius, badge.Right - radius );
        var dx = point.X - centerX;
        var dy = (point.Y - badge.Center.Y) * 2 * radius / badge.Height;

        return dx * dx + dy * dy <= radius * radius;
    }

    private Outcome HoverBadge( Point2? point )
    {
        (int Index, long StackVersion)? hover = null;
        if ( point is { } at && PaintedBadgeLayout is { } layout && BadgeIndexAt( layout, at ) is { } index )
        {
            hover = (index, _owner.State.Surfaces.Version);
        }

        if ( hover == _badgeHover )
        {
            return Outcome.Ignored;
        }

        _badgeHover = hover;

        return Outcome.Consumed;
    }

    private Outcome SelectBadge( ShapeId id )
    {
        _owner.Publisher.Select( [id], id );

        return Outcome.Consumed;
    }

    private void BuildMarkNumbers( DisplayListBuilder builder )
    {
        if ( !ShowsMarkNumbers || MarkNumbers( ) is not { Badges.Count: > 0 } marks )
        {
            _badgeHoverNodes = null;
            HoverBadge( null );

            return;
        }

        var hovers = BadgeHovers( marks );
        if ( HoveredBadgeIndex is { } hovered )
        {
            builder.Add( hovers[hovered].Badge );
            builder.Add( hovers[hovered].Tooltip );

            return;
        }

        builder.Add( _markNumbers! );
    }

    private BadgeHoverNodes[] BadgeHovers( QuestionMarksVisual marks )
    {
        var ui = _owner.UiText;
        if ( _badgeHoverNodes is { } cached && ReferenceEquals( cached.Layout, marks ) && ReferenceEquals( cached.Text, ui ) )
        {
            return cached.Nodes;
        }

        var hint = ui.Capture.QuestionBadgeTooltip;
        var text = _owner.State.ShapeContext.TextLayout;
        var measured = text.Layout( hint, new( FontNames.Sans, BadgeTooltipFontSize ), null, ui.Language ).Size;
        var size = new Size2( MathF.Ceiling( measured.Width ) + BadgeTooltipPadding, BadgeTooltipHeight );
        var tooltip = new WidgetVisual( WidgetKinds.Tooltip, hint );
        var tooltipKey = new NodeKey( NodeLayer.Overlay, BadgeTooltipName, 0 );
        var badges = new BadgeHoverNodes[marks.Badges.Count];

        for ( var index = 0; index < badges.Length; index++ )
        {
            var badge = _markNumbers! with { Payload = marks with { HoveredBadgeIndex = index } };
            var anchor = marks.ToScreen.Transform( QuestionMarksVisual.HoverBounds( marks.Badges[index].Bounds ) );
            var bounds = Popover.Anchor( anchor, size, marks.View.Size );
            badges[index] = new( badge, new( tooltipKey, bounds, NodeSpace.Screen, tooltip ) { Language = ui.Language } );
        }

        _badgeHoverNodes = (marks, ui, badges);

        return badges;
    }
}
