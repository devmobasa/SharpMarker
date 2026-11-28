using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Widgets;

public sealed partial class WidgetLayout
{
    /// <summary>
    /// The slider's track and readout as the painter shows them. The box's retained data is used again only while it was made from the
    /// same inputs: the track's range, scale, ticks, curve, unit and look, where the knob sits, whether it reads "Mixed", the value the
    /// readout shows and the language it is written in. A value outside the range sits at the same end as another, so the value is
    /// compared, not only the knob.
    /// </summary>
    private static SliderVisual? SliderData( WidgetBox box, string? activeSlider, float? rawFraction, UiText text )
    {
        if ( box.Widget is not Slider track )
        {
            return null;
        }

        var dragging = box.Widget.Id == activeSlider && rawFraction is not null;
        var fraction = dragging ? rawFraction!.Value : track.Fraction( track.Value );

        // A drag replaces "Mixed" with the value being previewed.
        var mixed = track.Mixed && !dragging;
        var value = dragging ? track.At( fraction ) : track.Value;
        if ( box.Slider is { } kept && box.SliderLanguage == text.Language && box.SliderValue.Equals( value ) && IsShowing( kept, track, fraction, mixed ) )
        {
            return kept;
        }

        var readout = mixed && (track.Inline || track.Compact)
            ? text.Paint.Mixed
            : text.Paint.SliderValue( value * track.DisplayScale, track.Unit, track.Inline && !track.Compact );
        var sliderData = new SliderVisual( track.Minimum, track.Maximum, fraction, track.DisplayScale, track.Ticks, track.Curve,
            track.Unit, track.Inline, mixed, track.Compact )
        { Readout = readout, Presentation = track.Presentation };

        box.Slider = sliderData;
        box.SliderLanguage = text.Language;
        box.SliderValue = value;

        return sliderData;
    }

    /// <summary>Whether retained slider data was made from this track with the knob at <paramref name="fraction"/>.</summary>
    private static bool IsShowing( SliderVisual kept, Slider track, float fraction, bool mixed ) =>
        kept.Minimum == track.Minimum && kept.Maximum == track.Maximum && kept.Fraction == fraction && kept.DisplayScale == track.DisplayScale &&
        kept.Ticks.AsSpan( ).SequenceEqual( track.Ticks.AsSpan( ) ) && kept.Curve == track.Curve && kept.Unit == track.Unit &&
        kept.Inline == track.Inline && kept.Mixed == mixed && kept.Compact == track.Compact && kept.Presentation == track.Presentation;
}
