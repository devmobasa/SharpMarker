using System.Text;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

public sealed class ShapeDragModifierKeysSettingsTests
{
    [AvaloniaFact]
    public async Task CheckboxDefaultsOnSavesReloadsAndUsesBothLanguageCaptions( )
    {
        var rows = new StringBuilder( );
        foreach ( var language in new[] { "en", "zh-CN" } )
        {
            var text = ConfiguratorLanguages.Shipped.Resolve( language, new( ) );
            await SettingsWindowTests.WithText( text, async ( window, document, paths ) =>
            {
                var field = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "drawing", "shapeDragModifierKeys" ) );
                Assert.True( field.IsChecked );
                Assert.Equal( "gestures", SettingsCatalog.Structure( "drawing", "shapeDragModifierKeys" ).Group );
                rows.AppendLine( $"{language}\t{SettingsCatalog.Setting( "drawing", "shapeDragModifierKeys", text ).Label}" );

                field.IsChecked = false;
                Assert.False( document.Config.Drawing.ShapeDragModifierKeys );

                Assert.True( await document.SaveAsync( ) );
                Assert.False( new ConfigurationStore( paths ).Load( ).Config.Drawing.ShapeDragModifierKeys );

                await document.ReloadAsync( discard: true );
                Assert.False( document.Config.Drawing.ShapeDragModifierKeys );
                window.Rebuild( );
                field = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( "drawing", "shapeDragModifierKeys" ) );
                Assert.False( field.IsChecked );

                field.IsChecked = true;
                Assert.True( document.Config.Drawing.ShapeDragModifierKeys );

                Assert.True( await document.SaveAsync( ) );
                Assert.True( new ConfigurationStore( paths ).Load( ).Config.Drawing.ShapeDragModifierKeys );
            }, section: "drawing" );
        }

        GoldenFile.AssertMatches( rows.ToString( ), nameof( ShapeDragModifierKeysSettingsTests ) );
    }
}
