using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>
/// The settings a palette step can preview over the ones kept. A change of the toolbar's settings as shown counts in the toolbar revision,
/// and of the status line's or the input HUD's options as shown in the chrome revision, whether the kept value or the preview changed it.
/// </summary>
public sealed partial class AppState
{
    private PalettePreview? _palettePreview;

    internal PalettePreview? PalettePreview
    {
        get => _palettePreview;
        set
        {
            var shown = Shown;
            _palettePreview = value;
            CountShownChange( shown );
        }
    }

    private ToolSettings? _previewTools;

    public ToolSettings? PreviewTools
    {
        get => PalettePreview?.Tools ?? _previewTools;
        internal set => _previewTools = value;
    }

    /// <summary>The preview over the document and who holds it; a palette step's preview is shown over it without taking it.</summary>
    internal PreviewSlot PreviewSlot { get; } = new( );

    internal ScenePreview? Overlay => PalettePreview?.Overlay ?? PreviewSlot.Current;

    private ToolbarConfig _toolbar = null!;

    public ToolbarConfig Toolbar
    {
        get => PalettePreview?.Toolbar ?? _toolbar;
        internal set
        {
            var shown = Shown;
            _toolbar = value;
            CountShownChange( shown );
        }
    }

    private PresentationConfig _statusBarOptions = new( );

    public PresentationConfig StatusBarOptions
    {
        get => PalettePreview?.Status ?? _statusBarOptions;
        internal set
        {
            var shown = Shown;
            _statusBarOptions = value;
            CountShownChange( shown );
        }
    }

    /// <summary>The input HUD as the overlay shows it: the configuration, at the position last chosen in the overlay.</summary>
    private InputHudConfig _inputHudOptions = new( );

    public InputHudConfig InputHudOptions
    {
        get => PalettePreview?.Hud ?? _inputHudOptions;
        internal set
        {
            var shown = Shown;
            _inputHudOptions = value;
            CountShownChange( shown );
        }
    }

    /// <summary>The toolbar's settings and the status line's and input HUD's options as shown, to tell which a change replaced.</summary>
    private (ToolbarConfig Toolbar, PresentationConfig Status, InputHudConfig Hud) Shown => (Toolbar, StatusBarOptions, InputHudOptions);

    private void CountShownChange( (ToolbarConfig Toolbar, PresentationConfig Status, InputHudConfig Hud) before )
    {
        if ( !ReferenceEquals( before.Toolbar, Toolbar ) )
        {
            _toolbarRevision++;
        }

        if ( !ReferenceEquals( before.Status, StatusBarOptions ) || !ReferenceEquals( before.Hud, InputHudOptions ) )
        {
            _chromeRevision++;
        }
    }
}
