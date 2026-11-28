using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class ToolkitLanguageTests
{
    [AvaloniaTheory]
    [InlineData( false, "Cut", "Copy", "Paste" )]
    [InlineData( true, "[!! Cut !!]", "[!! Copy !!]", "[!! Paste !!]" )]
    [InlineData( null, "剪切", "复制", "粘贴" )]
    public async Task TextAndNumericEditorsUseTheSelectedFlyoutAfterRepeatedSwitches( bool? pseudo, string cut, string copy, string paste )
    {
        await PresetsTestHost.Run( async host =>
        {
            var selected = ConfiguratorTestText.ForScenario( pseudo );
            host.Window.ApplyLanguage( selected );
            AssertFlyout( host.Find<TextBox>( "preset_0_name" ), [cut, copy, paste] );
            EditorTests.SelectSection( host.Window, SettingsCatalogNames.Drawing );
            var number = host.Find<NumericUpDown>( "drawing_defaultThickness" );
            number.ApplyTemplate( );
            AssertFlyout( Assert.Single( number.GetVisualDescendants( ).OfType<TextBox>( ) ), [cut, copy, paste] );
            host.Window.ApplyLanguage( ConfiguratorText.English );
            AssertFlyout( host.Find<TextBox>( EditorNames.SettingsSearch ), ["Cut", "Copy", "Paste"] );
            host.Window.ApplyLanguage( selected );
            AssertFlyout( host.Find<TextBox>( EditorNames.SettingsSearch ), [cut, copy, paste] );
            await Task.CompletedTask;
        } );
    }

    [AvaloniaFact]
    public async Task ChoicesKeepTheKitsFocusRingAfterTheLanguageChanges( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Window.ApplyLanguage( ConfiguratorTestText.ForScenario( null ) );
            EditorTests.SelectSection( host.Window, SettingsCatalogNames.Drawing );
            var choice = host.Window
                .GetVisualDescendants( )
                .OfType<ComboBox>( )
                .First( );

            var adorner = choice.FocusAdorner;
            Assert.NotNull( adorner );

            var ring = Assert.IsType<Border>( adorner.Build( ) );

            Assert.Same( CompanionTheme.Brushes.Focus, ring.BorderBrush );
            await Task.CompletedTask;
        } );
    }

    private static void AssertFlyout( TextBox field, string[] expected )
    {
        field.ContextFlyout!.ShowAt( field );
        var flyout = Assert.IsType<MenuFlyout>( field.ContextFlyout );
        try
        {
            Assert.Equal( expected, flyout.Items.OfType<MenuItem>( ).Select( item => item.Header?.ToString( ) ) );
        }
        finally
        {
            flyout.Hide( );
        }
    }
}
