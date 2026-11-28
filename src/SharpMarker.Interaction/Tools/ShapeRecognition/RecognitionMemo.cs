using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Interaction.Tools.ShapeRecognition;

/// <summary>A growing stroke's frames share one immutable recognition for unchanged input, put on the board's paper when it has some.</summary>
public sealed class RecognitionMemo
{
    private (int Count, Point2 First, Point2 Last, StrokeShape Ink, int Sensitivity, float Zoom, Paper Paper)? _key;

    private Shape? _shape;

    private static readonly ShapeKindRegistry Kinds = KindCatalog.Create( );

    public Shape? Get( IReadOnlyList<Point2> points, StrokeShape ink, int sensitivity ) => Get( points, ink, sensitivity, 1, null, Paper.Plain );

    public Shape? Get( IReadOnlyList<Point2> points, StrokeShape ink, int sensitivity, float zoom, ShapeContext? context, Paper paper )
    {
        if ( points.Count == 0 )
        {
            return null;
        }

        var key = (points.Count, points[0], points[^1], ink, sensitivity, zoom, paper);
        if ( _key != key )
        {
            _shape = AtScreenScale( points, ink, sensitivity, zoom, context ) is { } shape
                ? Kinds
                    .For( shape )
                    .SnapToPaper( shape, paper, Drawn( ink, points ) )
                : null;
            _key = key;
        }

        return _shape;
    }

    /// <summary>Where the stroke began and ended on the board, which decide where a recognized line goes on its paper.</summary>
    private static (Point2 Start, Point2 End) Drawn( StrokeShape ink, IReadOnlyList<Point2> points ) =>
        (new( ink.Placement.Origin.X + points[0].X, ink.Placement.Origin.Y + points[0].Y ),
            new( ink.Placement.Origin.X + points[^1].X, ink.Placement.Origin.Y + points[^1].Y ));

    private static Shape? AtScreenScale( IReadOnlyList<Point2> points, StrokeShape ink, int sensitivity, float zoom, ShapeContext? context )
    {
        if ( zoom == 1 || context is null )
        {
            return ShapeRecognizer.Recognize( points, ink, sensitivity );
        }

        var screen = points
            .Select( point => new Point2( point.X * zoom, point.Y * zoom ) )
            .ToArray( );

        var recognized = ShapeRecognizer.Recognize( screen, ink with { Placement = default }, sensitivity );
        if ( recognized is null )
        {
            return null;
        }

        var kind = Kinds.For( recognized );
        var bounds = kind.LocalBounds( recognized, context );
        var scaled = new Rect2( bounds.Left / zoom, bounds.Top / zoom, bounds.Right / zoom, bounds.Bottom / zoom );
        var resized = kind.Resize( recognized, bounds, scaled, new( ResizeAnchor.TopLeft ), context );

        return resized with
        {
            Placement = new( ink.Placement.Origin + new Vector2( recognized.Placement.Origin.X / zoom, recognized.Placement.Origin.Y / zoom ),
                ink.Placement.Rotation )
        };
    }
}
