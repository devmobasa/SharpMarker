namespace Tessera.Tokens;

/// <summary>Neutral dark and light appearances, authored once for every frontend.</summary>
public static class NeutralTokens
{
    /// <summary>The hue every neutral grey leans towards.</summary>
    private const double NeutralHue = 265;

    private const double AccentHue = 256;

    private const double SuccessHue = 150;

    private const double WarningHue = 80;

    private const double DangerHue = 25;

    public static TesseraPalette Dark { get; } = DarkPalette( );

    public static TesseraPalette Light { get; } = LightPalette( );

    public static TesseraMetrics Metrics { get; } = new( );

    public static TesseraTypography Type { get; } = new( );

    public static TesseraPalette DarkPalette( )
    {
        var white = ArgbColor.White;
        var accent = ColorMath.Oklch( 0.56, 0.17, AccentHue );

        return new( )
        {
            Page = Grey( 0.185 ),
            Sunken = Grey( 0.165 ),
            Surface = Grey( 0.215 ),
            Raised = Grey( 0.255 ),
            Control = Grey( 0.25 ),
            ControlHover = Grey( 0.28 ),
            ControlPressed = Grey( 0.23 ),
            Input = Grey( 0.19 ),
            InputHover = Grey( 0.205 ),
            Text = Grey( 0.955, 0.003 ),
            TextMuted = Grey( 0.74, 0.008 ),
            TextFaint = Grey( 0.6, 0.008 ),
            TextOnAccent = white,
            TextAccent = ColorMath.Oklch( 0.74, 0.13, AccentHue ),
            BorderMuted = ColorMath.WithAlpha( white, 0.06 ),
            Border = ColorMath.WithAlpha( white, 0.09 ),
            BorderStrong = ColorMath.WithAlpha( white, 0.16 ),
            Accent = accent,
            AccentHover = ColorMath.Oklch( 0.6, 0.17, AccentHue ),
            AccentPressed = ColorMath.Oklch( 0.5, 0.16, AccentHue ),
            Focus = ColorMath.Oklch( 0.72, 0.15, AccentHue ),
            Hover = ColorMath.WithAlpha( white, 0.05 ),
            Pressed = ColorMath.WithAlpha( white, 0.08 ),
            Selected = ColorMath.WithAlpha( accent, 0.2 ),
            TextSelection = ColorMath.WithAlpha( accent, 0.45 ),
            Track = Grey( 0.33 ),
            TrackHover = Grey( 0.37 ),
            Knob = Grey( 0.985, 0 ),
            Scrim = ColorMath.WithAlpha( ArgbColor.Black, 0.45 ),
            DangerAction = ColorMath.Oklch( 0.56, 0.19, DangerHue ),
            DangerActionHover = ColorMath.Oklch( 0.6, 0.19, DangerHue ),
            Success = DarkStatus( SuccessHue ),
            Warning = DarkStatus( WarningHue ),
            Danger = DarkStatus( DangerHue ),
            Info = DarkStatus( AccentHue )
        };
    }

    public static TesseraPalette LightPalette( )
    {
        var black = ArgbColor.Black;
        var accent = ColorMath.Oklch( 0.56, 0.18, AccentHue );

        return new( )
        {
            Page = Grey( 0.965, 0.003 ),
            Sunken = Grey( 0.94, 0.005 ),
            Surface = ArgbColor.White,
            Raised = ArgbColor.White,
            Control = ArgbColor.White,
            ControlHover = Grey( 0.975, 0.003 ),
            ControlPressed = Grey( 0.94, 0.005 ),
            Input = ArgbColor.White,
            InputHover = Grey( 0.985, 0.002 ),
            Text = Grey( 0.225, 0.006 ),
            TextMuted = Grey( 0.47, 0.01 ),
            TextFaint = Grey( 0.58, 0.01 ),
            TextOnAccent = ArgbColor.White,
            TextAccent = ColorMath.Oklch( 0.5, 0.17, AccentHue ),
            BorderMuted = ColorMath.WithAlpha( black, 0.07 ),
            Border = ColorMath.WithAlpha( black, 0.12 ),
            BorderStrong = ColorMath.WithAlpha( black, 0.22 ),
            Accent = accent,
            AccentHover = ColorMath.Oklch( 0.6, 0.18, AccentHue ),
            AccentPressed = ColorMath.Oklch( 0.5, 0.17, AccentHue ),
            Focus = accent,
            Hover = ColorMath.WithAlpha( black, 0.05 ),
            Pressed = ColorMath.WithAlpha( black, 0.09 ),
            Selected = ColorMath.WithAlpha( accent, 0.14 ),
            TextSelection = ColorMath.WithAlpha( accent, 0.3 ),
            Track = Grey( 0.82, 0.01 ),
            TrackHover = Grey( 0.78, 0.01 ),
            Knob = ArgbColor.White,
            Scrim = ColorMath.WithAlpha( black, 0.3 ),
            DangerAction = ColorMath.Oklch( 0.55, 0.2, DangerHue ),
            DangerActionHover = ColorMath.Oklch( 0.6, 0.2, DangerHue ),
            Success = LightStatus( SuccessHue ),
            Warning = LightStatus( WarningHue ),
            Danger = LightStatus( DangerHue ),
            Info = LightStatus( AccentHue )
        };
    }

    private static ArgbColor Grey( double lightness, double chroma = 0.005 ) => ColorMath.Oklch( lightness, chroma, NeutralHue );

    private static StatusColors DarkStatus( double hue ) =>
        new( ColorMath.Oklch( 0.78, 0.13, hue ), ColorMath.Oklch( 0.3, 0.05, hue ), ColorMath.Oklch( 0.42, 0.08, hue ) );

    private static StatusColors LightStatus( double hue ) =>
        new( ColorMath.Oklch( 0.48, 0.15, hue ), ColorMath.Oklch( 0.95, 0.04, hue ), ColorMath.Oklch( 0.85, 0.08, hue ) );
}
