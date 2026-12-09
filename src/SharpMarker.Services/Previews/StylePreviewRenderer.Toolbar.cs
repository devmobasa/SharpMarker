using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using ToolbarIcons = SharpMarker.Interaction.Names.ProtocolNames;

namespace SharpMarker.Services.Previews;

public sealed partial class StylePreviewRenderer
{
    private const int ToolbarPreviewColumns = 9;

    private const int ToolbarPreviewDrawingScale = 2;

    private const float ToolbarPreviewInset = 4;

    private const float ToolbarPreviewGap = 1;

    /// <summary>Draws the layout's visible tools in their configured order, using the overlay's chrome renderer.</summary>
    public RasterPixels RenderToolbarLayout( AppConfig draft, ToolbarLayout layout, int width, int height, double scale )
    {
        var toolbar = draft.Toolbar with { Layout = layout };
        var tools = ToolbarCatalog.Ordered( ToolbarCatalog.LayoutTools( layout ), toolbar );
        var logicalWidth = width * ToolbarPreviewDrawingScale;
        var logicalHeight = height * ToolbarPreviewDrawingScale;
        var nodes = ChromePanel( logicalWidth, logicalHeight );
        foreach ( var tool in tools )
        {
            var id = ToolbarCatalog.IdOf( tool );
            if ( toolbar.ShownIn( layout, id ) )
            {
                var bounds = ToolbarPreviewButton( nodes.Count - 1, logicalWidth );
                nodes.Add( new( new( NodeLayer.Chrome, ChromePreviewOwner, nodes.Count ), bounds, NodeSpace.Screen,
                    new WidgetVisual( WidgetKinds.Button, "" ) { IconKey = ToolbarIcon( tool, id ), Checked = tool == CommandNames.EnterPenMode } ) );
            }
        }

        return RenderChromeNodes( draft.Ui, logicalWidth, logicalHeight, scale / ToolbarPreviewDrawingScale, nodes.ToImmutable( ) );
    }

    private static Rect2 ToolbarPreviewButton( int index, int width )
    {
        var cell = (width - 2 * ToolbarPreviewInset) / ToolbarPreviewColumns;
        var x = ToolbarPreviewInset + index % ToolbarPreviewColumns * cell;
        var y = ToolbarPreviewInset + index / ToolbarPreviewColumns * cell;

        return new( x, y, x + cell - ToolbarPreviewGap, y + cell - ToolbarPreviewGap );
    }

    private static string ToolbarIcon( string tool, string id ) => tool switch
    {
        CommandNames.ToggleLaserPointer => ToolbarIcons.ToolLaser,
        CommandNames.ToggleSpotlight => ToolbarIcons.ToolSpotlight,
        CommandNames.ToggleHighlightPointer => ToolbarIcons.ToolHighlightPointer,
        _ => id
    };
}
