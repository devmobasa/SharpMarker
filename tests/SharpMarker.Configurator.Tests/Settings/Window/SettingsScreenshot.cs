using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Shows the Settings window over temporary files, arranges one state and captures it at every scale of that state.</summary>
internal static class SettingsScreenshot
{
    internal static async Task Render( string name, Func<EditorWindow, ConfigurationDocument, Task> arrange, HyprlandKeySource? hyprland = null,
        ConfiguratorText? text = null )
    {
        var root = Directory.CreateTempSubdirectory( "sm-next-settings-shot-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, text ?? ConfiguratorText.English, ConfiguratorLanguages.Shipped, hyprland: hyprland );
            window.Show( );
            window.Rebuild( );
            window.UpdateLayout( );
            try
            {
                await arrange( window, document );
                window.UpdateLayout( );
                await ScreenshotScales.CaptureAll( window, name );
            }
            finally
            {
                document.Update( _ => new AppConfig( ) );
                Assert.True( await document.SaveAsync( ) );
                window.Close( );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }
}
