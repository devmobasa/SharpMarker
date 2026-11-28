using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface
{
    /// <summary>Where the toolbar's menu opened, and on what size of output.</summary>
    private (Size2 Output, float X, float Y)? _held;

    /// <summary>
    /// The toolbar's own menu keeps the size it opened at, and takes the new one when it next opens. Drawn at the toolbar's size, its
    /// size slider would grow and move under the pointer as it was dragged.
    /// </summary>
    public override float CoordinateScale => _pane == ChromeMenuNames.Toolbar ? _openingScale : App.Toolbar.Scale;

    /// <summary>
    /// The toolbar's menu stays where it opened for as long as the output does. A growing toolbar shrinks the free area, which would otherwise push
    /// the slider down the screen in the middle of a drag; the menu is drawn over the toolbar, so nothing hides it.
    /// </summary>
    private (float X, float Y) Place( float x, float y )
    {
        if ( _pane != ChromeMenuNames.Toolbar )
        {
            return (x, y);
        }

        if ( _held?.Output != App.Viewport.Size )
        {
            _held = (App.Viewport.Size, x, y);
        }

        return (_held.Value.X, _held.Value.Y);
    }

    private Slider ToolbarSizeSlider( )
    {
        var scale = App.Toolbar.Scale;

        return new( ChromeMenuNames.ToolbarSize, ChromeMenuNames.ToolbarSize, scale, ToolbarScaleLimits.Minimum, ToolbarScaleLimits.Maximum )
        {
            Label = App.UiText.Popup.Chrome.Size,
            Inline = true,
            Snap = SizeSteps.Step,
            WheelStep = SizeSteps.Step
        };
    }

    /// <summary>The toolbar follows the slider as it moves, and the size is saved once, when it is let go.</summary>
    private sealed class ToolbarSizeEdit( IToolbarSizeEditContext app ) : IPropertyEdit
    {
        private readonly float _before = app.Toolbar.Scale;

        public bool Preview( string id, PropertyValue value )
        {
            if ( id != ChromeMenuNames.ToolbarSize || value is not PropertyValue.Number number )
            {
                return false;
            }

            app.PreviewToolbarSize( number.Value );

            return true;
        }

        public Outcome Commit( ) => app.Toolbar.Scale == _before ? Outcome.Consumed : app.KeepToolbarSize( );

        public void Cancel( ) => app.PreviewToolbarSize( _before );
    }
}
