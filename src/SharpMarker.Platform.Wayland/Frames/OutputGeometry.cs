using SharpMarker.Domain;

namespace SharpMarker.Platform.Wayland;

/// <summary>Output orientation reported by <c>wl_output.transform</c>. Quarter turns exchange native axes.</summary>
internal enum OutputTransform
{
    Normal,
    Rotated90,
    Rotated180,
    Rotated270,
    Flipped,
    Flipped90,
    Flipped180,
    Flipped270,
}

/// <summary>A width and height in whole pixels. Positivity is checked by the operations that require it.</summary>
internal readonly record struct PixelSize( int Width, int Height )
{
    public bool IsPositive => Width > 0 && Height > 0;

    public long Area => ( long ) Width * Height;

    public override string ToString( ) => $"{Width}x{Height}";
}

/// <summary>An output's rectangle in the compositor's logical (global layout) coordinate space.</summary>
internal readonly record struct LogicalRect( int X, int Y, int Width, int Height )
{
    public PixelSize Size => new( Width, Height );

    internal bool Contains( Point2 point ) =>
        point.X >= X && point.X < ( long ) X + Width && point.Y >= Y && point.Y < ( long ) Y + Height;

    public override string ToString( ) => $"{Width}x{Height} at {X},{Y}";

    /// <summary>True when the two rectangles share any area. Touching edges do not overlap.</summary>
    public bool Overlaps( LogicalRect other ) => ( long ) X < ( long ) other.X + other.Width &&
                                                 ( long ) other.X < ( long ) X + Width &&
                                                 ( long ) Y < ( long ) other.Y + other.Height &&
                                                 ( long ) other.Y < ( long ) Y + Height;
}

/// <summary>
/// One output's metadata as committed at <c>wl_output.done</c>. It holds copied values only,
/// so workers and the pure resolver never touch live Wayland objects.
/// </summary>
/// <param name = "Name">Capture name: <c>wl_output.name</c> on v4, otherwise an optional xdg-output name.</param>
/// <param name = "Mode">Current mode in hardware orientation, when advertised.</param>
/// <param name = "Transform">Output transform; quarter turns swap <see cref = "Mode"/> axes. Absent when unrecognized.</param>
/// <param name = "Logical">xdg-output logical position and size, when xdg-output v3 is bound.</param>
/// <param name = "RefreshMilliHz">Current refresh rate in millihertz; unknown rates use the 60 Hz fallback.</param>
internal sealed record OutputGeometry( string? Name, PixelSize? Mode, OutputTransform? Transform, LogicalRect? Logical, int RefreshMilliHz = 60_000 )
{
    /// <summary>
    /// Native pixels in the output's presented orientation, which is also the upright orientation of a capture.
    /// Absent when the mode or transform is unknown.
    /// </summary>
    public PixelSize? OrientedMode => Mode is not { } mode || Transform is not { } transform ? null :
        IsQuarterTurn( transform ) ? new PixelSize( mode.Height, mode.Width ) : mode;

    /// <summary>The output as capture workers see it: logical placement and upright native size, zero where unknown.</summary>
    internal static SharpMarker.Domain.CaptureGeometry Capture( OutputGeometry? output )
    {
        var logical = output?.Logical;
        var native = output?.OrientedMode;

        return new( output?.Name, logical?.X ?? 0, logical?.Y ?? 0, logical?.Width ?? 0, logical?.Height ?? 0, native?.Width ?? 0,
            native?.Height ?? 0 );
    }

    public override string ToString( ) => $"{Name ?? "<unnamed>"}: mode {Mode?.ToString( ) ?? "unknown"}, transform {Transform?.ToString( )
        ?? "unknown"}, logical {Logical?.ToString( ) ?? "unknown"}";

    private static bool IsQuarterTurn( OutputTransform transform ) =>
        transform is OutputTransform.Rotated90 or OutputTransform.Rotated270 or OutputTransform.Flipped90 or OutputTransform.Flipped270;
}
