using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Core;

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
