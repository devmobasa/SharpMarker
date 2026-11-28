using SharpMarker.Domain;

namespace SharpMarker.Interaction.Canvas;

/// <summary>Bounds in selection axes; transforms explicitly map those axes to the document.</summary>
internal sealed record SelectionFrame( Rect2 Bounds, float Angle )
{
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
}
