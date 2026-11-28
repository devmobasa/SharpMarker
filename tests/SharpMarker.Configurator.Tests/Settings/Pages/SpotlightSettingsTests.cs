using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Configurator;

namespace SharpMarker.Configurator.Tests;

public sealed class SpotlightSettingsTests
{
    [AvaloniaFact]
    public async Task TheOverlayPageEditsAndSavesAllThreeSpotlightSettings( )
    {
        var root = Directory.CreateTempSubdirectory( "spotlight-settings-ui-" );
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
                Slider( window, "spotlightMagnification" ).Value = 2.25;
                Slider( window, "spotlightDimOpacity" ).Value = 0.8;
                Slider( window, "spotlightFeather" ).Value = 0.35;
                Assert.True( await document.SaveAsync( ) );
                var saved = new ConfigurationStore( paths ).Load( ).Config.Overlay;
                Assert.Equal( 2.25f, saved.SpotlightMagnification );
                Assert.Equal( 0.8f, saved.SpotlightDimOpacity );
                Assert.Equal( 0.35f, saved.SpotlightFeather );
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

    private static Slider Slider( Window window, string key ) => window.GetVisualDescendants( ).OfType<Slider>( )
        .Single( field => field.Name == FieldNames.Of( ConfiguratorSections.Overlay, key ) );
}
