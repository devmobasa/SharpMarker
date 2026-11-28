using System.Collections.Immutable;
using System.Globalization;

namespace SharpMarker.Services.Diagnostics;

public static partial class DoctorRows
{
    public static ImmutableArray<DoctorRow> PerformanceRows( FramePerformance performance, DoctorText text )
    {
        ArgumentNullException.ThrowIfNull( performance );
        ArgumentNullException.ThrowIfNull( text );

        if ( performance.Buckets.IsDefaultOrEmpty )
        {
            return [new( text.Sections[DoctorSectionId.Performance], text.Labels[DoctorLabel.PerformanceUnavailable], DoctorStatus.Info )];
        }

        var active = performance.Buckets
            .Where( bucket => bucket.Frames > 0 )
            .ToArray( );

        var mean = active.Length == 0 ? 0 : active.Average( bucket => bucket.P95Ms );
        var peak = active.Length == 0 ? 0 : active.Max( bucket => bucket.MaximumMs );

        return
        [
            Metric(DoctorLabel.FrameNow, performance.Buckets[^1].P95Ms, text),
            Metric(DoctorLabel.FrameMean, mean, text),
            Metric(DoctorLabel.FramePeak, peak, text),
            Metric(DoctorLabel.FrameBudget, performance.BudgetMs, text),
            Metric(DoctorLabel.ProcessReady, performance.ReadyMs, text),
            Metric(DoctorLabel.HideShown, performance.FirstShownMs, text),
            new(text.Labels[DoctorLabel.FrameActivity], performance.Buckets[^1].Frames.ToString(CultureInfo.InvariantCulture), DoctorStatus.Info)
        ];
    }

    private static DoctorRow Metric( DoctorLabel label, double? value, DoctorText text )
    {
        var shown = value is { } milliseconds ? milliseconds.ToString( "0.00", CultureInfo.InvariantCulture ) + " ms" : text.NotSet;

        return new( text.Labels[label], shown, DoctorStatus.Info );
    }
}
