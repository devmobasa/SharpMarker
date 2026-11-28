namespace SharpMarker.Domain;

/// <summary>Copied output geometry, without any live protocol object.</summary>
public readonly record struct CaptureGeometry( string? Name, int X, int Y, int LogicalWidth, int LogicalHeight, int NativeWidth, int NativeHeight )
{
    /// <summary>
    /// Named, with positive sizes, and one scale gives both logical sizes. A compositor rounds or truncates each axis, so the scales a logical
    /// size allows run from native / (logical + 1) to native / (logical - 0.5), and the two axes' ranges must meet: 2560x1440 at 1.5 is
    /// logically 1707x960, and 1600x2560 at 1.75 is 914x1463, though neither has an exact ratio.
    /// </summary>
    public bool Complete => !string.IsNullOrWhiteSpace( Name ) &&
                            LogicalWidth > 0 &&
                            LogicalHeight > 0 &&
                            NativeWidth > 0 &&
                            NativeHeight > 0 &&
                            Math.Max( Lowest( NativeWidth, LogicalWidth ), Lowest( NativeHeight, LogicalHeight ) ) <=
                            Math.Min( Highest( NativeWidth, LogicalWidth ), Highest( NativeHeight, LogicalHeight ) );

    public long NativePixels => ( long ) NativeWidth * NativeHeight;

    private static double Lowest( int native, int logical ) => ( double ) native / (logical + 1);

    private static double Highest( int native, int logical ) => native / Math.Max( logical - 0.5, 0.5 );
}
