#if WAYSCRIBER_DIAGNOSTICS
using System.Diagnostics;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;
using SkiaSharp;

namespace SharpMarker.Rendering;

public readonly record struct ViewFrameDiagnostics(
    string Path, float Ratio, int DamageCount, double DamageArea, double TargetArea, bool Clamped, int Bands, string PixelFormat,
    double BuildMs, double ChromeDamageMs, double SharpPaintMs, double BackdropMs, double DocumentCompositeMs, double ChromePaintMs,
    double TotalMs, bool? AdaptiveSharp, double? SharpEstimateMs, double BackdropEstimateMs, double TransformEstimateMs, string Frozen );

public sealed partial class FrameComposer
{
    private ViewFrameDiagnostics _metrics;

    private void BeginMetrics( SKBitmap target, Viewport viewport )
    {
        var asset = viewport.Frozen?.Asset;
        _metrics = new( "none", 1, 0, 0, ( double ) target.Width * target.Height, false, 0, target.ColorType.ToString( ),
            0, 0, 0, 0, 0, 0, 0, null, null, 0, 0,
            asset is null ? "none" : _backdrop.IsPending( asset.Value ) ? "pending" : "ready" );
    }

    private FrameResult CompleteMetrics( FrameResult result, long started ) => result with
    {
        ViewDiagnostics = _metrics with
        {
            TotalMs = Stopwatch.GetElapsedTime( started ).TotalMilliseconds,
            AdaptiveSharp = _viewPolicy.LatchedChoice,
            SharpEstimateMs = _viewPolicy.SharpEstimate,
            BackdropEstimateMs = _viewPolicy.BackdropEstimate,
            TransformEstimateMs = _viewPolicy.TransformEstimate
        }
    };

    private void RecordDocumentComposite( Viewport viewport, Viewport? rasterViewport, SKBitmap? target, DamageRegions damage,
        double beforeClamp, long started )
    {
        var ratio = rasterViewport is null ? 1 : viewport.Zoom / rasterViewport.Zoom;
        _metrics = _metrics with
        {
            Path = CompositePath( rasterViewport, ratio ),
            Ratio = ratio,
            DamageCount = damage.Rectangles.Count,
            DamageArea = damage.Area,
            Clamped = _metrics.Clamped || beforeClamp != damage.Area,
            Bands = LastCompositeUsedBands && target is not null ? RasterBands.BandCount( target, damage.Rectangles ) : 1,
            DocumentCompositeMs = Stopwatch.GetElapsedTime( started ).TotalMilliseconds
        };
    }

    private string CompositePath( Viewport? rasterViewport, float ratio )
    {
        if ( rasterViewport is null )
        {
            return _metrics.Path;
        }

        if ( ratio == 1 )
        {
            return LocalNames.RatioOneBlit;
        }

        return LastCompositeUsedBands ? LocalNames.CachedBands : LocalNames.CachedSkia;
    }
}

file static class LocalNames
{
    internal const string RatioOneBlit = "ratio-1-blit";

    internal const string CachedBands = "cached-bands";

    internal const string CachedSkia = "cached-skia";
}
#endif
