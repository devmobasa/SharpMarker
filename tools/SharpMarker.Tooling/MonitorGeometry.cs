using System.Text.Json.Nodes;
using static SharpMarker.Tooling.ReceiptValues;

namespace SharpMarker.Tooling;

public sealed record CursorTarget( string Output, int Width, int Height, double X, double Y );

public static class MonitorGeometry
{
    public static JsonObject Validate( JsonArray monitors, string name, bool physical = true )
    {
        var matches = monitors
            .Where( monitor => Text( monitor?[PropertyNames.Name] ) == name )
            .ToArray( );

        if ( matches.Length != 1 )
        {
            throw new ArgumentException( "Select one connected monitor with --monitor." );
        }

        var monitor = matches[0]!.AsObject( );
        var width = Number( monitor[PropertyNames.Width] );
        var height = Number( monitor[PropertyNames.Height] );
        var scale = Number( monitor[PropertyNames.Scale] );
        if ( physical && (width != 3840 || height != 2160) )
        {
            throw new ArgumentException( "The physical baseline requires 3840×2160." );
        }

        if ( !double.IsFinite( scale ) || scale <= 0 || (physical && Math.Abs( scale - 1.67 ) > .005) )
        {
            throw new ArgumentException( "The physical baseline requires scale 1.67, including 5/3." );
        }

        if ( Number( monitor[PropertyNames.Transform] ) != 0 || Flag( monitor[LocalNames.Disabled] ) )
        {
            throw new ArgumentException( "Use an enabled, unrotated output." );
        }

        var refresh = Number( monitor[PropertyNames.RefreshRate] );
        if ( !double.IsFinite( refresh ) || refresh <= 0 )
        {
            throw new ArgumentException( "Monitor refresh rate is missing." );
        }

        return monitor;
    }

    public static CursorTarget Cursor( JsonArray monitors, double x, double y )
    {
        foreach ( var monitor in monitors
                     .OfType<JsonObject>( )
                     .Where( monitor => !Flag( monitor[LocalNames.Disabled] ) ) )
        {
            var scale = Number( monitor[PropertyNames.Scale] );
            if ( !double.IsFinite( scale ) || scale <= 0 )
            {
                continue;
            }

            var width = Number( monitor[PropertyNames.Width] );
            var height = Number( monitor[PropertyNames.Height] );
            if ( Number( monitor[PropertyNames.Transform] ) % 2 != 0 )
            {
                (width, height) = (height, width);
            }

            var logicalWidth = Logical( width, scale );
            var logicalHeight = Logical( height, scale );
            var localX = x - Number( monitor[PropertyNames.X] );
            var localY = y - Number( monitor[PropertyNames.Y] );
            if ( localX >= 0 && localX < logicalWidth && localY >= 0 && localY < logicalHeight )
            {
                return new( Text( monitor[PropertyNames.Name] ), logicalWidth, logicalHeight, localX, localY );
            }
        }

        throw new ArgumentException( "Original cursor is not on a connected output." );
    }

    public static int Logical( double pixels, double scale )
    {
        if ( !double.IsFinite( pixels ) || pixels <= 0 || !double.IsFinite( scale ) || scale <= 0 || pixels / scale > int.MaxValue )
        {
            throw new ArgumentOutOfRangeException( nameof( pixels ), "Output dimensions and scale must be finite and positive." );
        }

        return checked(( int ) Math.Floor( pixels / scale + .5 ));
    }
}

file static class LocalNames
{
    internal const string Disabled = "disabled";
}
