using System.Collections.Immutable;
using SharpMarker.Domain;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class StyleCommands
{
    internal static ToolSettings PresetTools( ToolSettings tools, Style style, TextStyle text, float highlighterOpacity )
    {
        var drawing = style with { Width = Math.Clamp( style.Width, tools.MinThickness, tools.MaxThickness ) };
        var styles = tools.Styles.ToImmutableDictionary( pair => pair.Key, pair => pair.Key switch
        {
            Tool.Highlighter => HighlighterLook( pair.Value, drawing.Width, highlighterOpacity ),
            Tool.Eraser => pair.Value,
            _ => drawing
        } );

        return tools.WithDrawingSettings( styles, text, tools.MinThickness, tools.MaxThickness, tools.SmoothingPasses );
    }
}
