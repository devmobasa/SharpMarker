using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>A question's committed marks and the viewport and crop that its bundle will use.</summary>
public sealed record QuestionMarksVisual( ImmutableArray<Shape> Shapes, ImmutableDictionary<AssetId, AssetInfo> Assets,
    ImmutableArray<ShapeId> DrawingOrder, Viewport View, Rect2? Region );
