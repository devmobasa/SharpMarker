using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Services.Previews;

public sealed partial class StylePreviewRenderer
{
    public static object DrawingPreviewKey( AppConfig draft ) => (draft.Drawing, StartingProfileKey( draft ));

    private static (ColorProfile BuiltIn, ImmutableArray<RenderColorMapping> Mappings) StartingProfileKey( AppConfig draft )
    {
        var (builtIn, custom) = RenderProfileViews.StartingProfile( draft );

        return (builtIn, custom?.Mappings ?? []);
    }

    /// <summary>The draft inputs that change this sample's pixels.</summary>
    public static object DrawingSampleKey( AppConfig draft, Tool tool )
    {
        var drawing = draft.Drawing;
        var profile = StartingProfileKey( draft );
        if ( tool == Tool.Text )
        {
            var halo = drawing.TextHalo ? ( TextHaloColor? ) drawing.TextHaloColor : null;
            var font = (drawing.FontFamily, drawing.FontSize, drawing.FontWeight, drawing.FontItalic);

            return (drawing.DefaultColor, font, drawing.TextBackground, halo, profile);
        }

        var thickness = Math.Clamp( drawing.DefaultThickness, drawing.MinThickness, drawing.MaxThickness );

        return (drawing.DefaultColor, thickness, drawing.SmoothingPasses, drawing.StrokeHalo, profile);
    }

    /// <summary>A pen or text sample in the style the next mark will use.</summary>
    public RasterPixels RenderDrawingSample( AppConfig draft, Tool tool, int width, int height, double scale, StylePreviewText text )
    {
        var tools = SessionDefaults.DefaultTools( draft );
        var slot = new PresetSlot( tool, tools.StyleFor( tool ), tools.Text ) { SmoothingPasses = tools.SmoothingPasses };

        return RenderSplitSample( slot, width, height, scale, text, RenderProfileViews.StartingCanvas( draft ), repeatOnBothBoards: true );
    }
}
