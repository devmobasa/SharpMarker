using System.Collections.Frozen;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Services.Capture;

/// <summary>Keeps the reason an annotated desktop capture was refused typed until the display owner formats it.</summary>
public static class AnnotatedCaptureNotices
{
    /// <summary>The worker text key of each refusal.</summary>
    private static readonly FrozenDictionary<AnnotatedCaptureBlock, WorkerCode> Codes = new Dictionary<AnnotatedCaptureBlock, WorkerCode>
    {
        [AnnotatedCaptureBlock.OutputUnknown] = WorkerCode.OutputUnknown,
        [AnnotatedCaptureBlock.IncompleteGeometry] = WorkerCode.IncompleteGeometry,
        [AnnotatedCaptureBlock.ViewportNotFullOutput] = WorkerCode.ViewportNotFullOutput,
        [AnnotatedCaptureBlock.LayoutAmbiguous] = WorkerCode.LayoutAmbiguous,
        [AnnotatedCaptureBlock.OverlappingOutputs] = WorkerCode.OverlappingOutputs
    }.ToFrozenDictionary( );

    public static WorkerNotice Refusal( AnnotatedCaptureBlock block ) => new WorkerCodeNotice( Codes[block] );
}
