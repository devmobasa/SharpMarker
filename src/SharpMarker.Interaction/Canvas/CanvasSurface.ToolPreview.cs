using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Canvas;

internal sealed partial class CanvasSurface
{
    private readonly ToolPreview _toolPreview = new( );

    /// <summary>Adds the tool preview beside a pointer resting on the canvas, when the toolbar setting asks for it.</summary>
    private void BuildToolPreview( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( _brush is { } pointer && ShowsToolPreview( ) )
        {
            _toolPreview.Add( builder, State, pointer, layout.Viewport );
        }
    }

    /// <summary>
    /// Whether the preview shows now. As Wayscriber's, only while idle: no stroke, drag, draft or text under way, no Laser or Spotlight, the
    /// mode allowing the preview and the pointer on the canvas rather than on a control or a panel.
    /// </summary>
    private bool ShowsToolPreview( ) => State.ShowToolPreview &&
                                        !HasGesture &&
                                        !State.Typing &&
                                        Presentation.Mode == PresentationMode.None &&
                                        !State.ChromeHidesToolPreview &&
                                        _app.PointerOwner?.Value is null or SurfaceNames.Canvas &&
                                        !State.HasSurfaceWith( SurfaceTraits.HidePresentation | SurfaceTraits.Modal );
}
