namespace SharpMarker.Config;

/// <summary>
/// How long the status line names a command run from the palette: Wayscriber 0.9's palette toast keeps 300–5000 ms. This version adds 0,
/// its default, for no notice.
/// </summary>
public static class PaletteNoticeLimits
{
    public const string Key = "paletteNoticeMs";

    public const int Off = 0;

    public const int MinimumMs = 300;

    public const int MaximumMs = 5000;

    /// <summary>Zero and below turn the notice off; any other value clamps to 300–5000 ms.</summary>
    public static int Normalize( int value ) => value <= Off ? Off : Math.Clamp( value, MinimumMs, MaximumMs );
}
