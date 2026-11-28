using SharpMarker.Config;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class InteractionRuntime
{
    internal Outcome ChooseToolDrag( CommandDef command, DragModifier modifier )
    {
        if ( DragShortcutBindings.ToolFor( command.Id ) is not { } tool )
        {
            return Outcome.Consumed;
        }

        var drawing = State.Config.Drawing;
        var previous = drawing.LeftDragBinding( modifier ).Tool;
        var changed = DragShortcutBindings.Choose( drawing, tool, modifier );
        var displaced = modifier != DragModifier.None && previous != tool ? UiText.Drag.Tools[previous] : null;
        var text = UiText.Drag.Shortcuts;
        var gesture = modifier == DragModifier.None ? text.None : text.Gesture( new( DragSettingNames.Left, modifier, null ) );
        var config = State.Config with { Drawing = changed };
        var outcome = ApplyConfiguration( config );
        State.Notices.Tell( text.Assigned( gesture, UiText.Drag.Tools[tool], displaced ) );

        return outcome.Combine( Outcome.With( new SaveConfiguration( State.Config ) ) );
    }
}
