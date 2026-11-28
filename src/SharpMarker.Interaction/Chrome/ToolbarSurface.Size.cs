using SharpMarker.Config;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarSurface
{
    private readonly ScrollAccumulator _sizeWheel = new( );

    /// <summary>Ctrl and the wheel size the toolbar, a notch to a step, as they size the palette. Over a slider the wheel stays that slider's.</summary>
    private Outcome? ResizeWheel( InputEvent input )
    {
        if ( input is not Scrolled { Mods: Modifiers.Ctrl } scroll || Layout.Hit( scroll.Position )?.Widget is Slider )
        {
            return null;
        }

        var notches = _sizeWheel.Take( scroll );

        return notches == 0 ? Outcome.Consumed : App.ResizeToolbar( App.Toolbar.Scale + notches * SizeSteps.Step );
    }
}
