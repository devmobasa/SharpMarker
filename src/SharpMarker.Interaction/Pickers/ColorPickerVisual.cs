using SharpMarker.Domain;
using SharpMarker.Interaction.Capture;

namespace SharpMarker.Interaction.Pickers;

/// <summary>
/// The colour picker as painted: the wheel at the shade's lightness with its knob, the sliders with their tracks and read-outs, and the old
/// and new colours. <see cref="Shade"/> is the colour as sRGB shows it, so the knob and the read-outs never claim more chroma than shown.
/// </summary>
public sealed record ColorPickerVisual( Rgba Old, Rgba Current, string Hex )
{
    public bool Upward { get; init; }

    public Oklch Shade { get; init; }

    public PickerLabels Labels { get; init; } = PickerLabels.Empty;

    public PickerReadouts Readouts { get; init; } = PickerReadouts.Empty;
}

/// <summary>The picker's fixed captions, kept from frame to frame while the language stays the same.</summary>
public sealed record PickerLabels( string Title, string Original, string Preview, string Lightness, string Chroma, string Hue, string Alpha )
{
    public static PickerLabels Empty { get; } = new( "", "", "", "", "", "", "" );

    public string For( PickerSlider slider ) => slider switch
    {
        PickerSlider.Lightness => Lightness,
        PickerSlider.Chroma => Chroma,
        PickerSlider.Hue => Hue,
        _ => Alpha
    };
}

/// <summary>The sliders' values as shown beside them, such as "62%", "0.193", "258°" and "100%".</summary>
public sealed record PickerReadouts( string Lightness, string Chroma, string Hue, string Alpha )
{
    public static PickerReadouts Empty { get; } = new( "", "", "", "" );

    public string For( PickerSlider slider ) => slider switch
    {
        PickerSlider.Lightness => Lightness,
        PickerSlider.Chroma => Chroma,
        PickerSlider.Hue => Hue,
        _ => Alpha
    };
}
