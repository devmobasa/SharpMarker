using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Names;
using Wayscriber.Interaction.Pickers;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Widgets;
using PropertyNames = Wayscriber.Interaction.Names.PropertyNames;
using ProtocolNames = Wayscriber.Interaction.Names.ProtocolNames;

namespace Wayscriber.Interaction.Chrome;

internal static partial class ToolbarStyles
{
    private const float PenFeelChipWidth = 96;

    private static void AddPenFeel( System.Collections.Generic.List<Widget> items, ToolSettings tools, IToolbarStylesContext app )
    {
        var fill = items.FindIndex( item => item.Id == WidgetIds.Fill );
        var index = fill < 0 ? items.Count : fill;
        if ( app.Config.Toolbar.StrokeControls == ToolbarStrokeControls.Panel )
        {
            items.Insert( index, new Toggle( SurfaceNames.PenFeel, ProtocolNames.ToolbarPenFeel, app.PenFeelOpen )
            {
                Look = WidgetLook.Pill,
                Opens = true,
                Label = app.UiText.ToolbarStyles.PenFeel,
                PreferredWidth = PenFeelChipWidth,
                Hint = PenFeel.Summary( tools.SmoothingPasses,
                    tools.CurrentTool == Tool.ShapePen ? app.Config.Drawing.RecognitionSensitivity : null, app.UiText.PenFeel )
            } );

            return;
        }

        var text = app.UiText.PenFeel;
        items.Insert( index++, LevelControl( PropertyNames.SmoothingProperty, tools.SmoothingPasses, text.SmoothingLabel, text.Smoothing, app ) );
        if ( tools.CurrentTool == Tool.ShapePen )
        {
            items.Insert( index, LevelControl( PropertyNames.DetectionProperty, app.Config.Drawing.RecognitionSensitivity, text.DetectionLabel,
                text.Detection, app ) );
        }
    }

    private static Slider LevelControl( string property, int value, string label, ImmutableArray<(string Name, string Hint)> levels, IToolbarStylesContext app )
    {
        var maximum = levels.Length - 1;
        var level = levels[value];

        return new Slider( property, property, value, 0, maximum )
        {
            Label = label,
            Hint = app.UiText.PenFeel.Stepped( label, level.Name, value, maximum ) + " · " + level.Hint,
            PreferredWidth = LevelControlLayout.Width,
            Presentation = app.Config.Toolbar.StrokeControls == ToolbarStrokeControls.Meter ? SliderPresentation.Meter : SliderPresentation.Stepper
        };
    }
}
