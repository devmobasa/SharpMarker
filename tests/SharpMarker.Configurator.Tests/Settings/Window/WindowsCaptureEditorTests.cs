using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator.Tests;

public sealed class WindowsCaptureEditorTests
{
    [AvaloniaFact]
    public async Task CaptureExamplesUseTheWindowsExportFormats( )
    {
        var directory = Directory.CreateTempSubdirectory( "windows-export-examples-" );
        try
        {
            var document = new ConfigurationDocument( new( AppPaths.ForProfile( directory.FullName ) ) );
            await document.LoadAsync( );
            document.Update( config => config with
            {
                Capture = config.Capture with { Format = "jpeg", FilenameTemplate = "Canvas", PdfFilenameTemplate = "Drawing" }
            } );
            var window = new EditorWindow( document, ConfiguratorText.English, ConfiguratorLanguages.Shipped,
                section: "capture", windowsPreview: true );
            window.Show( );
            try
            {
                Assert.Equal( "Saves as Canvas.png", AboutWindowTests.Find<TextBlock>( window, "capture_filenameTemplate_example" ).Text );
                Assert.Equal( "Saves as Drawing.pdf", AboutWindowTests.Find<TextBlock>( window, "capture_pdfFilenameTemplate_example" ).Text );
            }
            finally
            {
                window.Close( );
            }
        }
        finally
        {
            directory.Delete( recursive: true );
        }
    }
}
