using System.Globalization;
using System.Text.RegularExpressions;

namespace SharpMarker.Proofs.Compositors;

/// <summary>Reads the existing demo placement literals at the compositor boundary; never evaluates Lua on another compositor.</summary>
internal sealed record MonitorPlacement( int Width, int Height, int Left, int Top, double Scale, int Transform )
{
    internal static MonitorPlacement Parse( string rule )
    {
        var match = Regex.Match( rule, "^mode=\"(\\d+)x(\\d+)@60\",position=\"(-?\\d+)x(-?\\d+)\",scale=([0-9.]+)(?:,transform=(\\d+))?$" );
        Proof.Require( match.Success, "Unsupported monitor fixture placement: " + rule );
        var groups = match.Groups;

        return new( Integer( groups[1].Value ), Integer( groups[2].Value ), Integer( groups[3].Value ), Integer( groups[4].Value ),
            double.Parse( groups[5].Value, CultureInfo.InvariantCulture ), groups[6].Success ? Integer( groups[6].Value ) : 0 );
    }

    private static int Integer( string value ) => int.Parse( value, CultureInfo.InvariantCulture );
}
