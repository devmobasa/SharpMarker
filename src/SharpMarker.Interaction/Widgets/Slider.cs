using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using DomainTokens = global::SharpMarker.Domain;
using PropertyNames = SharpMarker.Interaction.Names.PropertyNames;

namespace SharpMarker.Interaction.Widgets;

public enum SliderCurve
{
    Linear, Width, TextSize
}

public sealed record Slider( string Id, string Property, float Value, float Minimum, float Maximum, SliderCurve Curve = SliderCurve.Linear ) : Widget( Id )
{
    public override WidgetKind Kind => WidgetKind.Slider;

    public string Unit => Property switch
    {
        PropertyNames.SmoothingProperty or PropertyNames.DetectionProperty => "",
        StepSectionNames.Pace => StepSectionNames.SecondsUnit,
        DomainTokens.DrawingPropertyNames.Sides or DomainTokens.DrawingPropertyNames.Label or DomainTokens.DrawingPropertyNames.Strength => "",
        DomainTokens.DrawingPropertyNames.Opacity or DomainTokens.DrawingPropertyNames.Bend or ChromeMenuNames.ToolbarSize => "%",
        DomainTokens.DrawingPropertyNames.HeadAngle or DomainTokens.DrawingPropertyNames.Rotation => "°",
        PropertyNames.SpotlightProperty => "×",
        _ => "px"
    };

    /// <summary>
    /// An inline slider is one panel row: its label in the label column, the track from the value column and its value at the
    /// right end. The toolbar keeps the stacked slider (label and value above a 116 px track).
    /// </summary>
    public bool Inline { get; init; }

    /// <summary>The selected objects disagree; the value reads "Mixed" until a change sets them all.</summary>
    public bool Mixed { get; init; }

    /// <summary>
    /// A compact slider is Wayscriber's: a 110 px track and, beside it, a chip with the value that takes typing and the wheel. The
    /// toolbar's style row uses it; its tooltip names the setting instead of a label above.
    /// </summary>
    public bool Compact { get; init; }

    /// <summary>Discrete toolbar levels reuse slider focus, tooltips, keys and scroll, without a drag track or text entry.</summary>
    public SliderPresentation Presentation { get; init; }

    /// <summary>The tooltip over a compact slider's value chip, such as "Thickness: click to type, scroll to adjust".</summary>
    public string? ValueHint { get; init; }

    public const float CompactWidth = 167;

    private const float ChipWidth = 44;

    private const float ChipGap = 5;

    /// <summary>The chip ends this far inside the cell, so the style row's last value sits as far from its edge as the colour button.</summary>
    private const float ChipInset = 4;

    /// <summary>The track starts this far inside the cell, so it stays clear of a chosen swatch's ring or the value chip before it.</summary>
    private const float TrackInset = 4;

    /// <summary>The compact knob's radius; the knob travels inside the track by it, so ticks and the pointer meet the knob.</summary>
    public const float KnobRadius = 7;

    public static Rect2 Track( Rect2 bounds ) => new( bounds.Left + 8, bounds.Top + bounds.Height / 2 + 7, MathF.Max( bounds.Left + 8, bounds.Right - 8 ),
        bounds.Top + bounds.Height / 2 + 7 );

    public static Rect2 Entry( Rect2 bounds ) => new( bounds.Right - 44, bounds.Top, bounds.Right, bounds.Top + bounds.Height / 2 );

    public static Rect2 Track( Rect2 bounds, bool inline )
    {
        if ( !inline )
        {
            return Track( bounds );
        }

        var left = bounds.Left + PanelGrid.ValueColumn + 6;
        var y = bounds.Top + bounds.Height / 2;

        return new( left, y, MathF.Max( left, bounds.Right - PanelGrid.ValueWidth - 8 ), y );
    }

    public static Rect2 Entry( Rect2 bounds, bool inline ) => inline
        ? new( MathF.Max( bounds.Left, bounds.Right - PanelGrid.ValueWidth ), bounds.Top, bounds.Right, bounds.Bottom )
        : Entry( bounds );

    /// <summary>A compact slider's knob travel: the track left of its chip, inset by the knob's radius.</summary>
    public static Rect2 CompactTrack( Rect2 bounds )
    {
        var left = bounds.Left + TrackInset + KnobRadius;
        var y = bounds.Top + bounds.Height / 2;

        return new( left, y, MathF.Max( left, bounds.Right - ChipInset - ChipWidth - ChipGap - KnobRadius ), y );
    }

    /// <summary>A compact slider's value chip, 44 by 24 at its right end.</summary>
    public static Rect2 CompactEntry( Rect2 bounds )
    {
        var y = bounds.Top + bounds.Height / 2;
        var right = bounds.Right - ChipInset;

        return new( MathF.Max( bounds.Left, right - ChipWidth ), y - 12, right, y + 12 );
    }

    /// <summary>
    /// Whether a point takes typing: a stacked or inline slider's value field, or a compact slider's chip and the gap before it, so a
    /// press beside the chip never jumps the value to its maximum.
    /// </summary>
    public bool HitsValue( Rect2 bounds, Point2 point ) => Compact
        ? point.X >=
          CompactTrack( bounds )
              .Right +
          KnobRadius &&
          bounds.Contains( point )
        : EntryIn( bounds )
            .Contains( point );

    public Rect2 TrackIn( Rect2 bounds ) => Compact ? CompactTrack( bounds ) : Track( bounds, Inline );

    public Rect2 EntryIn( Rect2 bounds ) => Compact ? CompactEntry( bounds ) : Entry( bounds, Inline );

    public float DisplayScale =>
        Property is DomainTokens.DrawingPropertyNames.Opacity or DomainTokens.DrawingPropertyNames.Bend or ChromeMenuNames.ToolbarSize ? 100 : 1;

    /// <summary>The value as its field shows it, such as "50%"; "Mixed" while the selected objects disagree.</summary>
    public string Readout( PaintText text ) => Mixed ? text.Mixed : text.SliderValue( Value * DisplayScale, Unit );

    /// <summary>The value's digits without the unit, which the typing box selects so the first key replaces them.</summary>
    public string Digits => Mixed ? "" : (Value * DisplayScale).ToString( ValueFormats.TwoDecimals, CultureInfo.InvariantCulture );

    public float WheelStep { get; init; } = 1;

    public float Snap { get; init; } = 1;

    private static readonly ImmutableArray<float> WidthTicks = [5, 10, 20];

    public ImmutableArray<float> Ticks => Curve == SliderCurve.Width ? WidthTicks : [];

    private float Power => Exponent( Minimum, Maximum, Curve );

    public static float Exponent( float minimum, float maximum, SliderCurve curve )
    {
        var midpoint = curve == SliderCurve.Width ? 10 : curve == SliderCurve.TextSize ? 48 : (minimum + maximum) / 2;

        return maximum - minimum < 20 || midpoint <= minimum ? 1 : Math.Clamp( MathF.Log2( (maximum - minimum) / (midpoint - minimum) ), 1, 3 );
    }

    public float At( float fraction )
    {
        if ( fraction <= 0 || Maximum <= Minimum )
        {
            return Minimum;
        }

        if ( fraction >= 1 )
        {
            return Maximum;
        }

        var raw = Minimum + (Maximum - Minimum) * MathF.Pow( fraction, Power );

        return Math.Clamp( MathF.Round( raw / Snap, MidpointRounding.AwayFromZero ) * Snap, Minimum, Maximum );
    }

    public float Fraction( float value ) => Maximum <= Minimum ? 0 : MathF.Pow( Math.Clamp( (value - Minimum) / (Maximum - Minimum), 0, 1 ), 1 / Power );
}
