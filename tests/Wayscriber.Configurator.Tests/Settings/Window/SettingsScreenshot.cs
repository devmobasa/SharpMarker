using Wayscriber.Config;
using Wayscriber.Services.Diagnostics;
using Wayscriber.Services.Integration;

namespace Wayscriber.Configurator.Tests;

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
            var integrationSetup = new IntegrationSetup( paths, root.FullName, Path.Combine( root.FullName, "no-systemctl" ) );
            var window = new EditorWindow( document, text ?? ConfiguratorText.English, ConfiguratorLanguages.Shipped, hyprland: hyprland,
                integrationSetup: integrationSetup )
            {
                DiagnosticsSource = static _ => Task.FromResult<DoctorReport?>( null )
            };

            window.Show( );
            window.UpdateLayout( );
            try
            {
                await arrange( window, document );
                window.UpdateLayout( );
                await ScreenshotScales.CaptureAll( window, name );
            }
            finally
            {
                SettingsProfile.Abandon( window );
                Assert.False( window.IsVisible );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }
}
