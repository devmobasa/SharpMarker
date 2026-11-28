using System.Globalization;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

internal sealed record OwnerPhase( double Time, string Phase, bool Waiting, double X, double Y, long Cpu, long Involuntary, long Voluntary, long Gc )
{
    internal static IReadOnlyList<OwnerPhase> Parse( string text )
    {
        var events = new List<OwnerPhase>( );
        foreach ( var line in text
                     .Split( '\n' )
                     .Where( line => line.StartsWith( "[owner] ", StringComparison.Ordinal ) ) )
        {
            var fields = Regex
                .Matches( line, LocalNames.W )
                .ToDictionary( match => match.Groups[1].Value, match => match.Groups[2].Value );

            events.Add( new( Long( LocalNames.Us ) / 1e6, fields[PropertyNames.Phase], fields[LocalNames.Waiting] == LocalNames.Value1,
                double.Parse( fields[PropertyNames.X], CultureInfo.InvariantCulture ), double.Parse( fields[PropertyNames.Y], CultureInfo.InvariantCulture ),
                Long( LocalNames.CpuNs ), Long( LocalNames.Involuntary ), Long( LocalNames.Voluntary ), Long( LocalNames.GcTicks ) ) );

            long Long( string key ) => long.Parse( fields[key], CultureInfo.InvariantCulture );
        }

        return events;
    }

    internal static IReadOnlyList<double> Durations( IReadOnlyList<OwnerPhase> events, string first, string last )
    {
        var result = new List<double>( );
        double? begin = null;
        foreach ( var item in events )
        {
            if ( item.Phase == first )
            {
                begin = item.Time;
            }
            else if ( item.Phase == last && begin is not null )
            {
                result.Add( (item.Time - begin.Value) * 1000 );
                begin = null;
            }
        }

        return result;
    }
}

file static class LocalNames
{
    internal const string CpuNs = "cpu_ns";

    internal const string GcTicks = "gc_ticks";

    internal const string Involuntary = "involuntary";

    internal const string Us = "us";

    internal const string Value1 = "1";

    internal const string Voluntary = "voluntary";

    internal const string W = "(\\w+)=([^ ]+)";

    internal const string Waiting = "waiting";
}
