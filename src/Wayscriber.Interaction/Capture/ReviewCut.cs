using System.Collections.Immutable;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Operations;
using Wayscriber.Interaction.Runtime.Core;

namespace Wayscriber.Interaction.Capture;

public enum ReviewCutAxis { Columns, Rows }

/// <summary>A half-open pixel band in the output of the preceding cuts.</summary>
public readonly record struct ReviewCut( ReviewCutAxis Axis, int Start, int End );

public sealed record PrepareReviewCuts( OperationId Operation, ReviewImage Source, PixelCrop Crop, ImmutableArray<ReviewCut> Cuts )
    : OperationRequest<ReviewImage>( Operation );
