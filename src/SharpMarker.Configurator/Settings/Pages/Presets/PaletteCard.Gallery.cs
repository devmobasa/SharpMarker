using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

internal sealed partial class PaletteCard
{
    private const string GallerySuffix = "gallery";

    private const double GalleryWidth = 168;

    private readonly ColorSwatchStrip _gallerySwatches = new( );

    private readonly TextBlock _galleryTitle = new( ) { TextWrapping = TextWrapping.Wrap };

    internal Button Gallery { get; }

    private Button BuildGallery( )
    {
        var content = new StackPanel { Spacing = CompanionTheme.Unit, Width = GalleryWidth, Children = { _galleryTitle, _gallerySwatches } };
        var button = new Button { Name = _prefix + GallerySuffix, Content = content, Theme = CompanionTheme.Kit.SecondaryButton };
        button.Padding = new Thickness( CompanionTheme.Unit );
        button.Click += ( _, _ ) => Reveal( );

        return button;
    }

    private void ShowGallery( ColorPalette palette )
    {
        var name = string.IsNullOrWhiteSpace( palette.Name ) ? _page.Text.Presets.PaletteName : palette.Name;
        _galleryTitle.Text = name;
        AutomationProperties.SetName( Gallery, name );
        _gallerySwatches.Show( palette.Colors );
    }
}
