using Wayscriber.Interaction.Operations;

namespace Wayscriber.Interaction.Runtime.Core;

public sealed record ReviewImage( ReadOnlyMemory<byte> Png, ReadOnlyMemory<byte> Preview, int Width, int Height, WorkerNotice Caption )
{
    public RegionReviewImage? Region { get; init; }
}
