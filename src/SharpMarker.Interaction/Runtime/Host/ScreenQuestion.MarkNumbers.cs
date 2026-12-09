using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public sealed partial class ScreenQuestion
{
    private DisplayNode? _markNumbers;

    private QuestionMarksVisual? MarkNumbers( )
    {
        var state = _owner.State;
        if ( _stage is not QuestionStage.Marking marking ||
             state.Viewport.Frozen is not { Verified: true } || state.Scene.Shapes.IsEmpty )
        {
            _markNumbers = null;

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

        return marks;
    }

    private ShapeId? BadgeAt( Point2 point )
    {
        if ( !CanTargetMark || !_owner.State.Config.Daemon.ShowQuestionMarkNumbers || _markNumbers?.Payload is not QuestionMarksVisual layout )
        {
            return null;
        }

        var transform = layout.ToScreen;
        var pixels = new Point2( (point.X - transform.Dx) / transform.M11, (point.Y - transform.Dy) / transform.M22 );

        foreach ( var badge in layout.Badges )
        {
            if ( BadgeContains( badge.Bounds, pixels ) )
            {
                return layout.Marks[badge.Number - 1].Shape.Id;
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

    private Outcome SelectBadge( ShapeId id )
    {
        _owner.Publisher.Select( [id], id );

        return Outcome.Consumed;
    }

    private void BuildMarkNumbers( DisplayListBuilder builder )
    {
        if ( _owner.State.Config.Daemon.ShowQuestionMarkNumbers && MarkNumbers( ) is { Badges.Count: > 0 } )
        {
            builder.Add( _markNumbers! );
        }
    }
}
