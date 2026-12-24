using System.Collections.Immutable;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Capture;

public enum ReviewCutAxis { Columns, Rows }

/// <summary>A half-open pixel band in the output of the preceding cuts.</summary>
public readonly record struct ReviewCut( ReviewCutAxis Axis, int Start, int End );

public sealed record PrepareReviewCuts( OperationId Operation, ReviewImage Source, PixelCrop Crop, ImmutableArray<ReviewCut> Cuts )
    : OperationRequest<ReviewImage>( Operation );
