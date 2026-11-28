namespace Tessera.Tokens;

/// <summary>Sizes on a 4-pixel grid: control heights, radii, edges, the focus ring and the switch.</summary>
public sealed record TesseraMetrics
{
    /// <summary>The grid step every spacing is a multiple of.</summary>
    public double Unit { get; init; } = 4;

    /// <summary>Buttons, fields, choices and segmented controls.</summary>
    public double ControlHeight { get; init; } = 28;

    /// <summary>Navigation items and icon buttons in dense lists.</summary>
    public double CompactHeight { get; init; } = 24;

    /// <summary>Badges, keycaps and check boxes.</summary>
    public double SmallRadius { get; init; } = 4;

    public double ControlRadius { get; init; } = 6;

    public double CardRadius { get; init; } = 10;

    public double WindowRadius { get; init; } = 12;

    public double BorderWidth { get; init; } = 1;

    public double FocusRingWidth { get; init; } = 2;

    /// <summary>Space between a control's edge and its focus ring.</summary>
    public double FocusRingGap { get; init; } = 1;

    /// <summary>The opacity of a disabled control.</summary>
    public double DisabledOpacity { get; init; } = 0.4;

    /// <summary>Icons in navigation items, headings and icon buttons: a 16-unit grid drawn with round strokes.</summary>
    public double IconSize { get; init; } = 16;

    public double SwitchWidth { get; init; } = 32;

    public double SwitchHeight { get; init; } = 18;

    public double SwitchKnob { get; init; } = 14;

    /// <summary><paramref name="steps"/> grid steps.</summary>
    public double Space( double steps ) => steps * Unit;

    /// <summary>How far the focus ring sits outside the control: its gap plus its width.</summary>
    public double FocusRingOutset => FocusRingGap + FocusRingWidth;
}

/// <summary>
/// Durations for state changes. With <see cref="Enabled"/> false, as for a person who asked for reduced motion, every change is
/// immediate.
/// </summary>
public sealed record TesseraMotion
{
    public static readonly TesseraMotion Reduced = new( ) { Enabled = false };

    public bool Enabled { get; init; } = true;

    /// <summary>Hover, press and checked changes of one control: a switch's knob, a button's fill.</summary>
    public TimeSpan Control { get; init; } = TimeSpan.FromMilliseconds( 120 );

    /// <summary>Popups and menus opening and closing.</summary>
    public TimeSpan Overlay { get; init; } = TimeSpan.FromMilliseconds( 150 );
}
