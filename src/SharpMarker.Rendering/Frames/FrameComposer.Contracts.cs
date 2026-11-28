using System.Collections.Immutable;
using System.Diagnostics;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SkiaSharp;

namespace SharpMarker.Rendering;

public sealed record FrameResult( Rect2? DeviceDamage, bool DocumentRepainted, int ChromePaints )
{
#if WAYSCRIBER_DIAGNOSTICS
    public ViewFrameDiagnostics? ViewDiagnostics { get; init; }

#endif
    public ImmutableArray<Rect2> Regions { get; init; } = [];

    public ImmutableArray<Rect2> DocumentRegions { get; init; } = [];

    public ImmutableArray<Rect2> ExposureRegions { get; init; } = [];

    public bool AdaptiveSharp { get; init; }

    public bool CachedViewResampled { get; init; }
}
