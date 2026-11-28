using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class StyleCommands
{
    /// <summary>
    /// Wayscriber's Pen feel steps, one level at a time. Nothing on screen changes until the next stroke, so a notice names the level reached,
    /// also at either end.
    /// </summary>
    private Outcome StepSmoothing( int step )
    {
        var level = Math.Clamp( State.Session.Tools.SmoothingPasses + step, 0, PresetSlots.MaximumSmoothingPasses );
        var outcome = _owner.SetPenSmoothing( level );
        var text = _owner.UiText.PenFeel;
        State.Notices.Tell( text.Stepped( text.SmoothingLabel, text.Smoothing[level].Name, level, PresetSlots.MaximumSmoothingPasses ) );

        return outcome;
    }

    private Outcome StepDetection( int step )
    {
        var level = Math.Clamp( State.Config.Drawing.RecognitionSensitivity + step, 0, PresetSlots.MaximumRecognitionSensitivity );
        var outcome = _owner.SetShapeDetection( level );
        var text = _owner.UiText.PenFeel;
        State.Notices.Tell( text.Stepped( text.DetectionLabel, text.Detection[level].Name, level, PresetSlots.MaximumRecognitionSensitivity ) );

        return outcome;
    }
}
