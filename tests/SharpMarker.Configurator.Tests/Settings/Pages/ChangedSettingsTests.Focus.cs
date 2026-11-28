using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class ChangedSettingsTests
{
    /// <summary>
    /// Resetting rows from the keyboard in the Changed view keeps going from where it was: the focus moves to the reset button of the row
    /// that took the reset row's place, and a refresh that changed nothing leaves the view, and the focus in it, as they were.
    /// </summary>
    [AvaloniaFact]
    public async Task ResettingAChangedRowMovesTheFocusToTheNextRowsReset( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Document.Update( config => config with
            {
                Drawing = config.Drawing with { FontSize = 40 },
                Capture = config.Capture with { Format = "jpg" }
            } );

            host.Window.Rebuild( );
            host.Click( "changed_settings" );
            var first = host.Find<Button>( "changed_reset_drawing_fontSize" );
            Assert.True( first.Focus( NavigationMethod.Tab ) );

            AboutWindowTests.Click( first );

            Assert.Equal( 20, host.Document.Config.Drawing.FontSize );
            var next = Assert.IsType<Button>( host.Window.FocusManager?.GetFocusedElement( ) );
            Assert.Equal( "changed_reset_capture_format", next.Name );

            host.Window.Rebuild( );
            await AboutWindowTests.Settle( );
            next = host.Find<Button>( "changed_reset_capture_format" );
            AboutWindowTests.Click( host.Find<Button>( EditorNames.CopyPath ) );
            await AboutWindowTests.Settle( );

            Assert.Same( next, host.Find<Button>( "changed_reset_capture_format" ) );
        }, section: SettingsCatalogNames.Drawing );
    }
}
