using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Configurator;

namespace SharpMarker.Configurator.Tests;

public sealed class PaletteSizeSettingTests
{
    [AvaloniaFact]
    public async Task TheSliderShowsThePaletteSizeAsAPercentageAndSavesItAsAScale( )
    {
        var root = Directory.CreateTempSubdirectory( "palette-size-ui-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            try
            {
                EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
                var slider = Field( window, "paletteScale" );

                Assert.Equal( (80, 250, 100), (slider.Minimum, slider.Maximum, slider.Value) );

                slider.Value = 170;
                Assert.True( await document.SaveAsync( ) );

                Assert.Equal( 1.7f, new ConfigurationStore( paths ).Load( ).Config.Overlay.PaletteScale );
            }
            finally
            {
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    [AvaloniaFact]
    public async Task TheRowsSliderCountsInWholeRowsAndSavesTheCount( )
    {
        var root = Directory.CreateTempSubdirectory( "palette-rows-ui-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, text: ConfiguratorText.English );
            window.Show( );
            try
            {
                EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
                var slider = Field( window, "paletteRows" );

                Assert.Equal( (6, 20, 10), (slider.Minimum, slider.Maximum, slider.Value) );

                slider.Value = 16;
                Assert.True( await document.SaveAsync( ) );

                Assert.Equal( 16, new ConfigurationStore( paths ).Load( ).Config.Overlay.PaletteRows );
            }
            finally
            {
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    private static Slider Field( Window window, string key ) => window
        .GetVisualDescendants( )
        .OfType<Slider>( )
        .Single( field => field.Name == FieldNames.Of( ConfiguratorSections.Overlay, key ) );
}
