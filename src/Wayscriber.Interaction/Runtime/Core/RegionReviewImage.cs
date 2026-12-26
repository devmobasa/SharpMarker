using Wayscriber.Domain;
using Wayscriber.Interaction.Operations;

namespace Wayscriber.Interaction.Runtime.Core;

/// <summary>The alternate committed rendering and the exact scene rectangle the captured pixels occupy.</summary>
public sealed record RegionReviewImage( ReviewImage? Drawings, SceneId Scene, Rect2 Bounds, bool IncludeDrawings )
{
    public WorkerNotice? DrawingsFailure { get; init; }
}
