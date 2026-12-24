using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Runtime.Core;

public abstract record ShapePreviewVisual
{
    /// <summary>Attached arrows as they will land when the shapes the preview moves land.</summary>
    public ImmutableDictionary<ShapeId, Shape> Followers { get; init; } = ImmutableDictionary<ShapeId, Shape>.Empty;
}
