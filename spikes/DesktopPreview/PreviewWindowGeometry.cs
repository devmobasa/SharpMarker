using Avalonia;

namespace SharpMarker.DesktopPreview;

/// <summary>Managed snapshot of the native readback; constructing it still requires AppKit and a physical window.</summary>
internal sealed record PreviewWindowGeometry( nint DisplayId, Rect ScreenFrame, Rect WindowFrame, Size ClientSize,
    PixelPoint Position, double RenderScaling, double BackingScale )
{
    internal IReadOnlyList<string> FindDifferences( PreviewDisplay display )
    {
        var differences = new List<string>( );
        // Identity and backing ratios are exact: a mismatch means a different screen or pixel density, not AppKit frame rounding.
        Compare( differences, "display ID", display.Id, DisplayId, display.Id == DisplayId );
        Compare( differences, "render scale", display.BackingScale, RenderScaling, display.BackingScale == RenderScaling );
        Compare( differences, "backing scale", display.BackingScale, BackingScale, display.BackingScale == BackingScale );

        Compare( differences, "screen size", display.LogicalSize, ScreenFrame.Size, AreSizesClose( display.LogicalSize, ScreenFrame.Size ) );
        Compare( differences, "native frame", ScreenFrame, WindowFrame, AreFramesClose( ScreenFrame, WindowFrame ) );
        Compare( differences, "client size", display.LogicalSize, ClientSize, AreSizesClose( display.LogicalSize, ClientSize ) );
        Compare( differences, "desktop position", display.Bounds.Position, Position, ArePositionsClose( display.Bounds.Position, Position ) );

        return differences;
    }

    private static void Compare<T>( List<string> differences, string name, T expected, T actual, bool matches )
    {
        if ( !matches )
        {
            differences.Add( FormattableString.Invariant( $"{name}: expected {expected}, actual {actual}" ) );
        }
    }

    private static bool AreFramesClose( Rect expected, Rect actual ) =>
        IsPointValueClose( expected.X, actual.X ) && IsPointValueClose( expected.Y, actual.Y ) && AreSizesClose( expected.Size, actual.Size );

    private static bool AreSizesClose( Size expected, Size actual ) =>
        IsPointValueClose( expected.Width, actual.Width ) && IsPointValueClose( expected.Height, actual.Height );

    private static bool IsPointValueClose( double expected, double actual ) => Math.Abs( expected - actual ) <= GeometryLimits.FrameTolerancePoints;

    private static bool ArePositionsClose( PixelPoint expected, PixelPoint actual ) =>
        Math.Abs( ( double ) expected.X - actual.X ) <= GeometryLimits.DesktopPositionTolerancePixels &&
        Math.Abs( ( double ) expected.Y - actual.Y ) <= GeometryLimits.DesktopPositionTolerancePixels;

    // AppKit frame values can round at sub-point boundaries; Avalonia's desktop origin is also rounded to an integer.
    private static class GeometryLimits
    {
        internal const double FrameTolerancePoints = 0.5;

        internal const int DesktopPositionTolerancePixels = 1;
    }
}
