namespace SharpMarker.Tooling;

public static class BaselineGestures
{
    private const int WidthRailSpan = 116;

    public static IReadOnlyList<string> Ordinary { get; } = ["toolbar", "width", "stroke", "spotlight"];

    public static string Prepare( string gesture )
    {
        Validate( gesture );

        return gesture switch
        {
            LocalNames.Toolbar => "warp 18 21\ndown\n",
            LocalNames.Width => "warp 106 68\ndown\n",
            TokenNames.Pan => "warp 900 600\ndown middle\n",
            TokenNames.Spotlight or TokenNames.Zoom => "warp 600 450\n",
            _ => "warp 400 400\ndown\n"
        };
    }

    public static (int X, int Y) MotionPoint( string gesture, int step )
    {
        Validate( gesture );
        ArgumentOutOfRangeException.ThrowIfNegative( step );

        var offset = Triangle( step * 3, 220 );
        var fraction = step / 420.0;

        return gesture switch
        {
            LocalNames.Toolbar => (18 + offset, 21 + offset * 170 / 220),
            LocalNames.Width => (48 + Triangle( WidthRailSpan / 2 + step * 2, WidthRailSpan ), 68),
            TokenNames.Pan => (900 - offset, 600 - offset * 170 / 220),
            TokenNames.Stroke => (400 + ( int ) (1000 * fraction), 400 + ( int ) (90 * Math.Sin( fraction * Math.PI * 6 ))),
            TokenNames.Spotlight => (600 + ( int ) (650 * fraction), 450 + ( int ) (150 * Math.Sin( fraction * Math.PI * 4 ))),
            _ => throw new ArgumentException( "Unknown pointer gesture: " + gesture )
        };
    }

    private static int Triangle( int index, int span )
    {
        var value = index % (2 * span);

        return value <= span ? value : 2 * span - value;
    }

    private static void Validate( string gesture )
    {
        if ( gesture is not (LocalNames.Toolbar or LocalNames.Width or TokenNames.Stroke or TokenNames.Spotlight or TokenNames.Pan or TokenNames.Zoom) )
        {
            throw new ArgumentException( "Unknown baseline gesture." );
        }
    }
}

file static class LocalNames
{
    internal const string Toolbar = "toolbar";

    internal const string Width = "width";
}
