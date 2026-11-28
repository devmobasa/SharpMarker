using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using ProtocolNames = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Interaction.Chrome;

internal static partial class ToolbarStyles
{
    internal const string SmoothingProperty = "pen-feel-smoothing";

    internal const string DetectionProperty = "pen-feel-detection";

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
        items.Insert( index++, LevelControl( SmoothingProperty, tools.SmoothingPasses, text.SmoothingLabel, text.Smoothing, app ) );
        if ( tools.CurrentTool == Tool.ShapePen )
        {
            items.Insert( index, LevelControl( DetectionProperty, app.Config.Drawing.RecognitionSensitivity, text.DetectionLabel, text.Detection, app ) );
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
