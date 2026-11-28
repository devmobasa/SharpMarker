using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Changed view of the Windows preview, which leaves out the settings the preview hides.</summary>
public sealed partial class ChangedSettingsTests
{
    /// <summary>A reset from the Changed view moves the focus among the rows it shows: past a hidden capture format, to the next shown row.</summary>
    [AvaloniaFact]
    public async Task AWindowsResetFocusesTheNextRowTheChangedViewShows( )
    {
        var capture = new CaptureConfig( ) with { FilenameTemplate = "shot_%H%M", Format = "jpg", CopyToClipboard = false };
        await WithWindowsWindow( new AppConfig( ) with { Capture = capture }, ( window, document ) =>
        {
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "changed_settings" ) );
            var first = AboutWindowTests.Find<Button>( window, "changed_reset_capture_filenameTemplate" );
            Assert.True( first.Focus( NavigationMethod.Tab ) );

            AboutWindowTests.Click( first );

            Assert.Equal( new CaptureConfig( ).FilenameTemplate, document.Config.Capture.FilenameTemplate );
            var next = Assert.IsType<Button>( window.FocusManager?.GetFocusedElement( ) );
            Assert.Equal( "changed_reset_capture_copyToClipboard", next.Name );
        } );
    }

    /// <summary>
    /// The Changed total and the sidebar's badges count the same settings, those the Windows preview shows: a hidden capture format counts
    /// in neither.
    /// </summary>
    [AvaloniaFact]
    public async Task WindowsSidebarBadgesCountTheSettingsTheChangedTotalCounts( )
    {
        var config = new AppConfig( ) with { Drawing = new DrawingConfig( ) with { FontSize = 40 }, Capture = new CaptureConfig( ) with { Format = "jpg" } };
        await WithWindowsWindow( config, ( window, _ ) =>
        {
            var editor = ConfiguratorText.English.Editor;
            var changed = AboutWindowTests.Find<Button>( window, "changed_settings" );
            Assert.Equal( editor.ChangedSection( editor.Changed, 1 ), AutomationProperties.GetName( changed ) );
            Assert.Contains( ", 1 changed", AutomationProperties.GetName( AboutWindowTests.Find<ListBoxItem>( window, "section_drawing" ) ) );
            Assert.Contains( ", 0 changed", AutomationProperties.GetName( AboutWindowTests.Find<ListBoxItem>( window, "section_capture" ) ) );
        } );
    }

    private static async Task WithWindowsWindow( AppConfig config, Action<EditorWindow, ConfigurationDocument> test )
    {
        var directory = Directory.CreateTempSubdirectory( "windows-changed-settings-" );
        try
        {
            var paths = AppPaths.ForProfile( directory.FullName );
            Assert.True( new ConfigurationStore( paths ).Save( config ).Success );
            var document = new ConfigurationDocument( new( paths ) );
            await document.LoadAsync( );
            var window = new EditorWindow( document, ConfiguratorText.English, ConfiguratorLanguages.Shipped,
                section: SettingsCatalogNames.Drawing, windowsPreview: true );
            window.Show( );
            try
            {
                test( window, document );
            }
            finally
            {
                await document.ReloadAsync( discard: true );
                window.Close( );
            }
        }
        finally
        {
            directory.Delete( recursive: true );
        }
    }
}
