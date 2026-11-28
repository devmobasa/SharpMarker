using System.Text.Json.Nodes;

namespace SharpMarker.Tooling;

internal sealed class TraceWindow
{
    internal List<long> Areas { get; } = [];

    internal List<double> Commits { get; } = [];

    internal List<double> Callbacks { get; } = [];

    internal List<PointerMotion> Motions { get; } = [];

    internal List<double> RenderTimes { get; } = [];

    internal List<double> TransientTimes { get; } = [];

    internal List<double> SettleTimes { get; } = [];

    internal List<(long Gen0, long Gen2)> Gc { get; } = [];

    internal (long Gen0, long Gen2)? PrecedingGc { get; set; }

    internal int DocumentRepaints { get; set; }

    internal int AdaptiveFrames { get; set; }

    internal int TransientRepaints { get; set; }

    internal int ExposureRefreshes { get; set; }

    internal int CachedResamples { get; set; }

    internal long DocumentPixels { get; set; }

    internal long ExposurePixels { get; set; }

    internal JsonObject Receipt( double start, double end, int width, int height, double framePeriod )
    {
        var duration = end - start;
        var ordered = Areas
            .Order( )
            .ToArray( );

        var firstGc = PrecedingGc ?? Gc.FirstOrDefault( );

        return new( )
        {
            [LocalNames.DurationS] = TraceStatistics.Rounded( duration, 3 ),
            [LocalNames.Commits] = Commits.Count,
            [LocalNames.CommitsPerS] = TraceStatistics.Rounded( Commits.Count / duration, 2 ),
            [ProtocolNames.FrameCallbacks] = Callbacks.Count,
            [LocalNames.CallbacksPerS] = TraceStatistics.Rounded( Callbacks.Count / duration, 2 ),
            [LocalNames.DamageMedianPx] = Areas.Count == 0 ? 0 : TraceStatistics.Median( Areas.Select( area => ( double ) area ) ),
            [LocalNames.DamageP95Px] = Areas.Count == 0 ? 0 : ordered[( int ) Math.Ceiling( ordered.Length * .95 ) - 1],
            [LocalNames.DamageMaxPx] = Areas.Count == 0 ? 0 : ordered[^1],
            [ProtocolNames.FullDamageCommits] = Areas.Count( area => area == ( long ) width * height ),
            [ProtocolNames.CommitIntervals] = TraceStatistics.Timing( TraceStatistics.Intervals( Commits ), framePeriod ),
            [ProtocolNames.CallbackIntervals] = TraceStatistics.Timing( TraceStatistics.Intervals( Callbacks ), framePeriod ),
            [ProtocolNames.RenderTimes] = TraceStatistics.Timing( RenderTimes ),
            [ProtocolNames.InputCadence] = TraceStatistics.InputCadence( Motions, Commits, Callbacks, start, end, framePeriod ),
            [ProtocolNames.DocumentRepaints] = DocumentRepaints,
            [ProtocolNames.AdaptiveSharpFrames] = AdaptiveFrames,
            [ProtocolNames.TransientDocumentRepaints] = TransientRepaints,
            [LocalNames.DocumentRepaintPixels] = DocumentPixels,
            [LocalNames.ExposurePixels] = ExposurePixels,
            [ProtocolNames.ExposureRefreshes] = ExposureRefreshes,
            [LocalNames.CachedViewResamples] = CachedResamples,
            [ProtocolNames.TransientRenderTimes] = TraceStatistics.Timing( TransientTimes ),
            [LocalNames.SettleRenderTimes] = TraceStatistics.Timing( SettleTimes ),
            [LocalNames.GcCollections] =
                Gc.Count == 0
                    ? null
                    : new JsonObject { [PropertyNames.Gen0] = Gc[^1].Gen0 - firstGc.Gen0, [PropertyNames.Gen2] = Gc[^1].Gen2 - firstGc.Gen2 }
        };
    }
}

file static class LocalNames
{
    internal const string CachedViewResamples = "cached_view_resamples";

    internal const string CallbacksPerS = "callbacks_per_s";

    internal const string Commits = "commits";

    internal const string CommitsPerS = "commits_per_s";

    internal const string DamageMaxPx = "damage_max_px";

    internal const string DamageMedianPx = "damage_median_px";

    internal const string DamageP95Px = "damage_p95_px";

    internal const string DocumentRepaintPixels = "document_repaint_pixels";

    internal const string DurationS = "duration_s";

    internal const string ExposurePixels = "exposure_pixels";

    internal const string GcCollections = "gc_collections";

    internal const string SettleRenderTimes = "settle_render_times";
}
