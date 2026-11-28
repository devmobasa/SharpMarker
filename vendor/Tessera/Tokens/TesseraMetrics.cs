namespace Tessera;

/// <summary>Sizes on a 4-pixel grid: control heights, radii, edges, the focus ring and the switch.</summary>
public sealed record TesseraMetrics
{
    private static readonly Tokens.TesseraMetrics Defaults = Tokens.NeutralTokens.Metrics;

    /// <summary>The grid step every spacing is a multiple of.</summary>
    public double Unit { get; init; } = Defaults.Unit;

    /// <summary>Buttons, fields, choices and segmented controls.</summary>
    public double ControlHeight { get; init; } = Defaults.ControlHeight;

    /// <summary>Navigation items and icon buttons in dense lists.</summary>
    public double CompactHeight { get; init; } = Defaults.CompactHeight;

    /// <summary>Badges, keycaps and check boxes.</summary>
    public double SmallRadius { get; init; } = Defaults.SmallRadius;

    public double ControlRadius { get; init; } = Defaults.ControlRadius;

    public double CardRadius { get; init; } = Defaults.CardRadius;

    public double WindowRadius { get; init; } = Defaults.WindowRadius;

    public double BorderWidth { get; init; } = Defaults.BorderWidth;

    public double FocusRingWidth { get; init; } = Defaults.FocusRingWidth;

    /// <summary>Space between a control's edge and its focus ring.</summary>
    public double FocusRingGap { get; init; } = Defaults.FocusRingGap;

    /// <summary>The opacity of a disabled control.</summary>
    public double DisabledOpacity { get; init; } = Defaults.DisabledOpacity;

    /// <summary>Icons in navigation items, headings and icon buttons: a 16-unit grid drawn with round strokes.</summary>
    public double IconSize { get; init; } = Defaults.IconSize;

    public double SwitchWidth { get; init; } = Defaults.SwitchWidth;

    public double SwitchHeight { get; init; } = Defaults.SwitchHeight;

    public double SwitchKnob { get; init; } = Defaults.SwitchKnob;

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
    private static readonly Tokens.TesseraMotion Defaults = new( );

    public static readonly TesseraMotion Reduced = new( ) { Enabled = false };

    public bool Enabled { get; init; } = Defaults.Enabled;

    /// <summary>Hover, press and checked changes of one control: a switch's knob, a button's fill.</summary>
    public TimeSpan Control { get; init; } = Defaults.Control;

    /// <summary>Popups and menus opening and closing.</summary>
    public TimeSpan Overlay { get; init; } = Defaults.Overlay;
}
