using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using PropertyNames = SharpMarker.Interaction.Names.PropertyNames;

namespace SharpMarker.Interaction.Widgets;

public partial class WidgetSurface
{
    /// <summary>Discrete controls publish through their surface's owner, as panel meters do.</summary>
    private Outcome SetLevel( Slider slider, int value )
    {
        if ( slider.Property == PropertyNames.SmoothingProperty )
        {
            return _app.SetPenSmoothing( value );
        }

        return _app.SetShapeDetection( value );
    }

    private Outcome PressLevel( Slider slider, Rect2 bounds, Point2 point )
    {
        var level = LevelControlLayout.LevelAt( slider, bounds, point );

        return level is { } value ? SetLevel( slider, value ) : Outcome.Consumed;
    }

    private Outcome ScrollLevel( Slider slider, Scrolled scroll )
    {
        var steps = _wheel.Take( scroll );

        return steps == 0 ? Outcome.Consumed : SetLevel( slider, Math.Clamp( ( int ) slider.Value + steps, 0, ( int ) slider.Maximum ) );
    }

    /// <summary>
    /// An arrow steps the focused slider by a step, or a level control by a level, beginning and committing an edit of its own. It waits
    /// while the grip, a slider or an edit is held, as the wheel does, since its edit would cancel a dragged slider's.
    /// </summary>
    private Outcome StepSlider( Slider focused, int direction )
    {
        if ( IsHeld )
        {
            return Outcome.Consumed;
        }

        if ( focused.Property == HighlightRingStyle.Property )
        {
            return _app.StepHighlightRadius( direction );
        }

        if ( focused.Presentation != SliderPresentation.Track )
        {
            return SetLevel( focused, Math.Clamp( ( int ) focused.Value + direction, 0, ( int ) focused.Maximum ) );
        }

        var edit = BeginEdit( focused.Property );
        edit?.Preview( focused.Property,
            new PropertyValue.Number( Math.Clamp( focused.Value + direction * focused.WheelStep, focused.Minimum, focused.Maximum ) ) );

        return edit?.Commit( ) ?? Outcome.Consumed;
    }
}
