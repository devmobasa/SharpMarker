using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

public static class WaylandTrace
{
    public static double? Timestamp( string line )
    {
        var clock = Regex.Match( line, LocalNames.DDDD, RegexOptions.CultureInvariant );
        if ( clock.Success )
        {
            return Clock( clock );
        }

        var old = Regex.Match( line, LocalNames.SDD, RegexOptions.CultureInvariant );

        return old.Success ? Number( old.Groups[1].Value ) / 1000 : null;
    }

    public static JsonObject Analyze( string text, int surface, double start, double end, int width, int height, double framePeriod = 1000d / 60 )
    {
        if ( !double.IsFinite( start ) ||
             !double.IsFinite( end ) ||
             end <= start ||
             width <= 0 ||
             height <= 0 ||
             !double.IsFinite( framePeriod ) ||
             framePeriod <= 0 )
        {
            throw new ArgumentException( "Trace analysis requires a finite positive window, buffer and refresh period." );
        }

        var state = new TraceWindow( );
        var rectangles = new List<TraceRectangle>( );
        var callbacks = new HashSet<int>( );
        var callPattern = new Regex( $@"wl_surface[#@]{surface}\.(\w+)\((.*)\)", RegexOptions.CultureInvariant );
        foreach ( var line in text.Split( '\n' ) )
        {
            if ( Render( state, line, start, end ) )
            {
                continue;
            }

            var now = Timestamp( line );
            if ( now is null )
            {
                continue;
            }

            var active = start <= now.Value && now.Value <= end;
            var motion = Regex.Match( line, LocalNames.WlPointerDMotionDDD, RegexOptions.CultureInvariant );
            if ( motion.Success )
            {
                state.Motions.Add( new( now.Value, Number( motion.Groups[1].Value ), Number( motion.Groups[2].Value ) ) );
            }

            var call = callPattern.Match( line );
            if ( call.Success )
            {
                switch ( call.Groups[1].Value )
                {
                    case LocalNames.DamageBuffer:
                        var numbers = call
                            .Groups[2]
                            .Value.Split( ',' )
                            .Select( value => long.Parse( value, CultureInfo.InvariantCulture ) )
                            .ToArray( );

                        var rectangle = new TraceRectangle( Math.Max( 0, numbers[0] ), Math.Max( 0, numbers[1] ), Math.Min( width, numbers[0] + numbers[2] ),
                            Math.Min( height, numbers[1] + numbers[3] ) );

                        if ( rectangle.Right > rectangle.Left && rectangle.Bottom > rectangle.Top )
                        {
                            rectangles.Add( rectangle );
                        }

                        break;
                    case LocalNames.Frame:
                        var registered = Regex.Match( call.Groups[2].Value, LocalNames.WlCallbackD, RegexOptions.CultureInvariant );
                        if ( registered.Success )
                        {
                            callbacks.Add( int.Parse( registered.Groups[1].Value, CultureInfo.InvariantCulture ) );
                        }

                        break;
                    case LocalNames.Commit:
                        if ( active )
                        {
                            state.Areas.Add( TraceStatistics.UnionArea( rectangles ) );
                            state.Commits.Add( now.Value );
                        }

                        rectangles.Clear( );

                        break;
                }
            }

            var callback = Regex.Match( line, LocalNames.WlCallbackDDone, RegexOptions.CultureInvariant );
            if ( callback.Success && callbacks.Remove( int.Parse( callback.Groups[1].Value, CultureInfo.InvariantCulture ) ) && active )
            {
                state.Callbacks.Add( now.Value );
            }
        }

        return state.Receipt( start, end, width, height, framePeriod );
    }

    private static bool Render( TraceWindow state, string line, double start, double end )
    {
        var render = Regex.Match( line, LocalNames.BaselineDDDDRenderMsD, RegexOptions.CultureInvariant );
        if ( !render.Success )
        {
            return false;
        }

        var when = Clock( render );
        var metrics = Regex
            .Matches( line, LocalNames.DocumentRepaintsExposureRefreshesDocumentPixelsExposurePixelsCachedViewResamplesAdaptiveSharpTransie )
            .ToDictionary( match => match.Groups[1].Value, match => long.Parse( match.Groups[2].Value, CultureInfo.InvariantCulture ), StringComparer.Ordinal );

        if ( when < start && metrics.Count > 0 )
        {
            state.PrecedingGc = (metrics[PropertyNames.Gen0], metrics[PropertyNames.Gen2]);
        }

        if ( start <= when && when <= end )
        {
            var cost = Number( render.Groups[4].Value );
            state.RenderTimes.Add( cost );
            if ( metrics.Count > 0 )
            {
                var repaint = checked(( int ) metrics[ProtocolNames.DocumentRepaints]);
                var transient = checked(( int ) metrics[PropertyNames.Transient]);
                var adaptive = checked(( int ) metrics.GetValueOrDefault( LocalNames.AdaptiveSharp ));
                state.DocumentRepaints += repaint;
                state.AdaptiveFrames += adaptive;
                state.TransientRepaints += repaint * transient * (1 - adaptive);
                state.ExposureRefreshes += checked(( int ) metrics[ProtocolNames.ExposureRefreshes]);
                state.CachedResamples += checked(( int ) metrics.GetValueOrDefault( LocalNames.CachedViewResamples ));
                state.DocumentPixels += metrics.GetValueOrDefault( LocalNames.DocumentPixels );
                state.ExposurePixels += metrics.GetValueOrDefault( LocalNames.ExposurePixels );
                if ( transient != 0 )
                {
                    state.TransientTimes.Add( cost );
                }
                else if ( repaint != 0 )
                {
                    state.SettleTimes.Add( cost );
                }

                state.Gc.Add( (metrics[PropertyNames.Gen0], metrics[PropertyNames.Gen2]) );
            }
        }

        return true;
    }

    private static double Clock( Match match ) => Number( match.Groups[1].Value ) * 3600 +
                                                  Number( match.Groups[2].Value ) * 60 +
                                                  Number( match.Groups[3].Value );

    private static double Number( string value ) => double.Parse( value, CultureInfo.InvariantCulture );
}

file static class LocalNames
{
    internal const string AdaptiveSharp = "adaptive_sharp";

    internal const string BaselineDDDDRenderMsD = "\\[baseline (\\d+):(\\d+):(\\d+(?:\\.\\d+)?)\\] render_ms=([\\d.]+)";

    internal const string CachedViewResamples = "cached_view_resamples";

    internal const string Commit = "commit";

    internal const string DamageBuffer = "damage_buffer";

    internal const string DDDD = "^\\[(\\d+):(\\d+):(\\d+(?:\\.\\d+)?)\\]";

    internal const string DocumentPixels = "document_pixels";

    internal const string DocumentRepaintsExposureRefreshesDocumentPixelsExposurePixelsCachedViewResamplesAdaptiveSharpTransie =
        "(document_repaints|exposure_refreshes|document_pixels|exposure_pixels|cached_view_resamples|adaptive_sharp|transient|gen0|gen2)=(\\d+)";

    internal const string ExposurePixels = "exposure_pixels";

    internal const string Frame = "frame";

    internal const string SDD = "^\\[\\s*(\\d+\\.\\d+)\\]";

    internal const string WlCallbackD = "wl_callback[#@](\\d+)";

    internal const string WlCallbackDDone = "wl_callback[#@](\\d+)\\.done";

    internal const string WlPointerDMotionDDD = "wl_pointer[#@]\\d+\\.motion\\(\\d+, ([\\d.-]+), ([\\d.-]+)";
}
