using System.Collections.Immutable;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;

namespace Wayscriber.Interaction.Canvas;

/// <summary>Bounds in selection axes; transforms explicitly map those axes to the document.</summary>
internal sealed record SelectionFrame( Rect2 Bounds, float Angle )
{
    /// <summary>Past this many objects their frames would be clutter, and would slow panning and zooming.</summary>
    internal const int MaximumOutlinedObjects = 200;

    internal Affine2 ToWorld => Affine2.Rotation( Angle, default );

    internal Affine2 FromWorld => Affine2.Rotation( -Angle, default );

    internal Point2 Center => ToWorld.Transform( Bounds.Center );

    internal static SelectionFrame? For( IReadOnlyList<Shape> shapes, ShapeKindRegistry kinds, ShapeContext context )
    {
        if ( shapes.Count == 0 )
        {
            return null;
        }

        var angle = shapes[0].Placement.Rotation;
        if ( shapes.Any( shape => MathF.Abs( ShapeTransforms.NormalizeAngle( shape.Placement.Rotation - angle ) ) > 0.0001f ) )
        {
            angle = 0;
        }

        var inverse = Affine2.Rotation( -angle, default );
        Rect2? bounds = null;
        foreach ( var shape in shapes )
        {
            var local = kinds
                .For( shape )
                .LocalBounds( shape, context );

            var projected = shape
                .Placement.Transform( local )
                .Then( inverse )
                .Transform( local );

            bounds = bounds?.Union( projected ) ?? projected;
        }

        return new( bounds!.Value, angle );
    }

    /// <summary>
    /// A frame for each selected object, a group counting as one, or none for a single object or for very many. The frame around the
    /// whole selection also surrounds what lies between the objects, so these show what is selected.
    /// </summary>
    internal static ImmutableArray<SelectionFrame> ForObjects( IReadOnlyList<Shape> shapes, ShapeKindRegistry kinds, ShapeContext context )
    {
        if ( shapes.Count < 2 )
        {
            return [];
        }

        var groups = new Dictionary<Guid, List<Shape>>( );
        foreach ( var shape in shapes )
        {
            var key = shape.Group?.Value ?? shape.Id.Value;
            if ( !groups.TryGetValue( key, out var members ) )
            {
                if ( groups.Count == MaximumOutlinedObjects )
                {
                    return [];
                }

                members = [];
                groups.Add( key, members );
            }

            members.Add( shape );
        }

        if ( groups.Count < 2 )
        {
            return [];
        }

        var frames = ImmutableArray.CreateBuilder<SelectionFrame>( groups.Count );
        foreach ( var members in groups.Values )
        {
            frames.Add( AroundInk( members, For( members, kinds, context )! ) );
        }

        return frames.MoveToImmutable( );
    }

    /// <summary>Bounds follow the middle of a line, so the frame grows by the widest stroke reach among its members to lie around what is seen.</summary>
    private static SelectionFrame AroundInk( List<Shape> members, SelectionFrame frame )
    {
        var padding = 0f;
        foreach ( var shape in members )
        {
            padding = MathF.Max( padding, ShapeStrokeBounds.InkPadding( shape ) );
        }

        return frame with { Bounds = frame.Bounds.Inflate( padding ) };
    }
}
