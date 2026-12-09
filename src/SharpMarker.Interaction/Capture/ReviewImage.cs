using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Capture;

public sealed record ReviewImage( ReadOnlyMemory<byte> Png, ReadOnlyMemory<byte> Preview, int Width, int Height, WorkerNotice Caption )
{

    public RegionReviewImage? Region { get; init; }
}

/// <summary>The alternate committed rendering and the exact scene rectangle the captured pixels occupy.</summary>
public sealed record RegionReviewImage( ReviewImage? Drawings, SceneId Scene, Rect2 Bounds, bool IncludeDrawings )
{
    public WorkerNotice? DrawingsFailure { get; init; }

}

public sealed record PrepareRegionReview( OperationId Operation, Session Snapshot, Viewport Viewport, AssetId Frozen, Rect2 Region, bool IncludeDrawings )
    : OperationRequest<ReviewImage>( Operation );

public sealed record InsertReviewedRegion( OperationId Operation, ReadOnlyMemory<byte> Png, PixelCrop Crop, SceneId Scene, Rect2 Bounds )
    : OperationRequest<ShapeClipboardResult>( Operation );

public sealed record DeliverReview( OperationId Operation, ReadOnlyMemory<byte> Png, PixelCrop Crop, bool Clipboard )
    : OperationRequest<OperationMessage>( Operation )
{
    /// <summary>An explicit region-review destination, independent of CopyToClipboard.</summary>
    public string? Sink { get; init; }

    /// <summary>Whether a region screenshot includes the drawings. A canvas export has no screenshot metadata.</summary>
    public bool? ScreenshotDrawings { get; init; }
}
