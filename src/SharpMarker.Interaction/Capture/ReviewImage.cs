using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Capture;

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
