using SharpMarker.Config;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ToolbarCommands
{
    private Outcome StepPreference( string command )
    {
        if ( command == StepSectionNames.Buttons )
        {
            return ConfigureToolbar( State.Toolbar with { StepSection = !State.Toolbar.StepSection } );
        }

        if ( command == StepSectionNames.Delay )
        {
            return ConfigureToolbar( State.Toolbar with { StepDelay = !State.Toolbar.StepDelay } );
        }

        var drawing = State.Config.Drawing;
        var undo = command is StepSectionNames.UndoLess or StepSectionNames.UndoMore;
        var count = undo ? drawing.CustomUndoSteps : drawing.CustomRedoSteps;
        var step = command is StepSectionNames.UndoMore or StepSectionNames.RedoMore ? 1 : -1;
        var changed = Math.Clamp( count + step, DrawingDefaultLimits.MinimumCustomSteps, DrawingDefaultLimits.MaximumCustomSteps );
        if ( changed == count )
        {
            return Outcome.Consumed;
        }

        State.Config = State.Config with
        {
            Drawing = undo ? drawing with { CustomUndoSteps = changed } : drawing with { CustomRedoSteps = changed }
        };

        return Outcome.With( new SaveConfiguration( State.Config ) );
    }

    internal Outcome SetReplayPace( int milliseconds )
    {
        var pace = Math.Clamp( milliseconds, ReplayPaceLimits.MinimumMs, ReplayPaceLimits.MaximumMs );
        if ( State.Config.Drawing.ReplayStepMs == pace )
        {
            return Outcome.Consumed;
        }

        State.Config = State.Config with { Drawing = State.Config.Drawing with { ReplayStepMs = pace } };

        return Outcome.With( new SaveConfiguration( State.Config ) );
    }
}
