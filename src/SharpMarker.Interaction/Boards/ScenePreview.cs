using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;

namespace SharpMarker.Interaction.Boards;

/// <summary>
/// Borrowed owner-thread preview. Resolution occurs at paint or explicit snapshot, never on motion. A one-to-many preview supplies its
/// own snapshot so inspection materializes exactly the scene its commit would publish.
/// </summary>
internal sealed class ScenePreview(
    Scene source,
    Func<Shape, Shape?> resolve,
    Func<Shape?>? added = null,
    bool renderAdded = true,
    Func<ShapePreviewVisual?>? visual = null,
    Func<Scene>? snapshot = null )
{
    internal Scene Source => source;

    internal ShapePreviewVisual? CaptureVisual( ) => visual?.Invoke( );

    internal Shape? Resolve( Shape shape ) => resolve( shape );

    internal Shape? Added => added?.Invoke( );

    internal bool RenderAdded => renderAdded;

    internal Scene Snapshot( )
    {
        if ( snapshot is not null )
        {
            return snapshot( );
        }

        var shapes = source
            .Shapes.Select( resolve )
            .OfType<Shape>( )
            .ToImmutableArray( );

        return source with { Shapes = Added is { } shape ? shapes.Add( shape ) : shapes };
    }
}

/// <summary>Immutable fixed-size ink blocks shared by consecutive live frames.</summary>
public sealed record InkBlock( ImmutableArray<Point2> Points, InkBlock? Previous )
{
    public ImmutableArray<float>? Pressure { get; init; }

    public int Count { get; } = (Previous?.Count ?? 0) + Points.Length;
}

public sealed record RecognizedShapeVisual( Shape Shape );

public sealed record InkVisual( StrokeShape Prototype, InkBlock? Blocks, ImmutableArray<Point2> Tail )
{
    public ImmutableArray<float>? TailPressure { get; init; }

    public bool HasPressure => TailPressure is not null;

    public float PressureAt( int index )
    {
        var count = Blocks?.Count ?? 0;
        if ( index >= count )
        {
            return TailPressure is { } tail ? tail[index - count] : 1;
        }

        var block = Blocks!;
        while ( index < (block.Previous?.Count ?? 0) )
        {
            block = block.Previous!;
        }

        return block.Pressure is { } pressure ? pressure[index - (block.Previous?.Count ?? 0)] : 1;
    }

    public bool StableCoverage { get; init; }

    public int Count => (Blocks?.Count ?? 0) + Tail.Length;

    public Point2 PointAt( int index )
    {
        var count = Blocks?.Count ?? 0;
        if ( index >= count )
        {
            return Tail[index - count];
        }

        var block = Blocks!;
        while ( index < (block.Previous?.Count ?? 0) )
        {
            block = block.Previous!;
        }

        return block.Points[index - (block.Previous?.Count ?? 0)];
    }
}
