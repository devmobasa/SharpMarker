using System.Globalization;
using System.Text.RegularExpressions;

namespace SharpMarker.Tooling;

internal sealed class CadenceWire
{
    private static readonly Regex Motion = new( LocalNames.WlPointerDMotionDDD );

    private static readonly Regex Done = new( LocalNames.WlCallbackDDoneD );

    internal List<PointerMotion> Motions { get; } = [];

    internal List<double> Callbacks { get; } = [];

    internal List<double> ClientCallbacks { get; } = [];

    internal List<double> Commits { get; } = [];

    internal int Unmatched { get; private set; }

    internal CadenceWire( string server, string client, int surface, double start, double end )
    {
        var sends = new Dictionary<string, List<double>>( StringComparer.Ordinal );
        foreach ( var line in server.Split( '\n' ) )
        {
            if ( WaylandTrace.Timestamp( line ) is not { } when )
            {
                continue;
            }

            foreach ( var match in new[] { Motion.Match( line ), Done.Match( line ) }.Where( match => match.Success ) )
            {
                var key = Key( match );
                if ( !sends.TryGetValue( key, out var times ) )
                {
                    times = [];
                    sends.Add( key, times );
                }

                times.Add( when );
            }
        }

        var commitPattern = new Regex( $@"wl_surface[#@]{surface}\.commit\(" );
        foreach ( var line in client.Split( '\n' ) )
        {
            if ( WaylandTrace.Timestamp( line ) is not { } when )
            {
                continue;
            }

            MatchMotion( line, when, sends, start, end );
            var done = Done.Match( line );
            if ( done.Success && MatchTime( done, when, sends ) is { } callback && start <= when && when <= end )
            {
                Callbacks.Add( callback );
                ClientCallbacks.Add( when );
            }

            if ( commitPattern.IsMatch( line ) && start <= when && when <= end )
            {
                Commits.Add( when );
            }
        }
    }

    private void MatchMotion( string line, double when, Dictionary<string, List<double>> sends, double start, double end )
    {
        var motion = Motion.Match( line );
        if ( !motion.Success )
        {
            return;
        }

        if ( MatchTime( motion, when, sends ) is { } sent )
        {
            Motions.Add( new( sent, double.Parse( motion.Groups[3].Value, CultureInfo.InvariantCulture ),
                double.Parse( motion.Groups[4].Value, CultureInfo.InvariantCulture ) ) );
        }
        else if ( start <= when && when <= end )
        {
            Unmatched++;
        }
    }

    private static string Key( Match match ) =>
        match.Groups.Count +
        ":" +
        string.Join( '|', match
            .Groups.Cast<Group>( )
            .Skip( 1 )
            .Select( group => group.Value ) );

    private static double? MatchTime( Match match, double when, Dictionary<string, List<double>> sends ) =>
        sends.TryGetValue( Key( match ), out var times )
            ? times
                .Where( value => -.001 <= when - value && when - value < 1 )
                .Select( value => ( double? ) value )
                .Max( )
            : null;
}

file static class LocalNames
{
    internal const string WlCallbackDDoneD = "wl_callback[#@](\\d+)\\.done\\((\\d+)";

    internal const string WlPointerDMotionDDD = "wl_pointer[#@](\\d+)\\.motion\\((\\d+), ([\\d.-]+), ([\\d.-]+)";
}
