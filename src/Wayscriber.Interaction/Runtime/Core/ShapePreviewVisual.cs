using System.Collections.Immutable;
using Wayscriber.Domain;

namespace Wayscriber.Interaction.Runtime.Core;

public abstract record ShapePreviewVisual
{
    /// <summary>Attached arrows as they will land when the shapes the preview moves land.</summary>
    public ImmutableDictionary<ShapeId, Shape> Followers { get; init; } = ImmutableDictionary<ShapeId, Shape>.Empty;
}
