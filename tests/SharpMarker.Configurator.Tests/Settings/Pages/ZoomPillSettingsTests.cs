using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class ZoomPillSettingsTests
{
    [AvaloniaFact]
    public async Task ZoomCardEditsAndSavesItsStyleBesideTheStatusFont( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            Assert.NotNull( AboutWindowTests.Find<Border>( window, "settings_card_overlay_zoom" ) );
            AboutWindowTests.Find<CheckBox>( window, "overlay_zoomPillOnlyWhenZoomed" ).IsChecked = true;
            var corner = FieldNames.Of( ConfiguratorSections.Overlay, "zoomPillPosition" ) + PositionPicker.PlaceInfix + "TopLeft";
            AboutWindowTests.Click( AboutWindowTests.Find<RadioButton>( window, corner ) );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, "overlay_zoomPillFontSize" ), "24" );
            SettingsWindowTests.Type( AboutWindowTests.Find<TextBox>( window, "overlay_zoomPillPadding" ), "12" );
            SettingsWindowTests.Type( AboutWindowTests.Find<ColorField>( window, "overlay_zoomPillBackground" ).HexBox, "#12345680" );
            SettingsWindowTests.Type( AboutWindowTests.Find<ColorField>( window, "overlay_zoomPillText" ).HexBox, "#abcdef" );
            FontPopoverTests
                .Field( window, "overlay_zoomPillFontFamily" )
                .Populate( new( [] ) );

            FontPopoverTests
                .Field( window, "overlay_statusBarFontFamily" )
                .Populate( new( [] ) );

            FontPopoverTests.ChooseTyped( window, "overlay_zoomPillFontFamily", "Serif" );
            FontPopoverTests.ChooseTyped( window, "overlay_statusBarFontFamily", "Monospace" );
            var labels = window
                .GetVisualDescendants( )
                .OfType<TextBlock>( );

            Assert.Contains( labels, block => block.Text == "Used when Show zoom pill is on" );
            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( ).Config.Overlay;
            Assert.True( saved.ZoomPillOnlyWhenZoomed );
            Assert.Equal( BadgePosition.TopLeft, saved.ZoomPillPosition );
            Assert.Equal( ("Serif", "Monospace"), (saved.ZoomPillFontFamily, saved.StatusBarFontFamily) );
            Assert.Equal( (24, 12), (saved.ZoomPillFontSize, saved.ZoomPillPadding) );
            Assert.Equal( ("#12345680", "#abcdef"), (saved.ZoomPillBackground, saved.ZoomPillText) );
        } );
    }

    [AvaloniaTheory]
    [InlineData( "zoomPillFontFamily" )]
    [InlineData( "statusBarFontFamily" )]
    public async Task UnknownFontWarningAndNoneChoiceUseTheExistingFontPicker( string key )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Overlay );
            var name = FieldNames.Of( ConfiguratorSections.Overlay, key );
            var font = FontPopoverTests.Field( window, name );
            font.Populate( new( [] ) );
            FontPopoverTests.ChooseTyped( font, "Unavailable Chrome Font" );
            await AboutWindowTests.Settle( );
            Assert.NotNull( font.IssueText );
            FontPopoverTests.Open( font );
            var popup = ( Control ) font.Popup.Content!;

            var reset = popup
                .GetLogicalDescendants( )
                .OfType<Button>( )
                .Single( button => button.Name == name + "_default" );

            AboutWindowTests.Click( reset );
            Assert.Equal( "", font.Value );
            Assert.Null( font.IssueText );
            Assert.Null( key == "zoomPillFontFamily" ? document.Config.Overlay.ZoomPillFontFamily : document.Config.Overlay.StatusBarFontFamily );
        } );
    }

    [Theory]
    [InlineData( "zoom controls live 100", "缩放 冻结", "zoomPillOnlyWhenZoomed" )]
    [InlineData( "zoom pill font", "缩放 字体", "zoomPillFontFamily" )]
    [InlineData( "zoom controls corner", "缩放 角落", "zoomPillPosition" )]
    [InlineData( "status bar font", "状态栏 字体", "statusBarFontFamily" )]
    public void ChromeStyleRowsHaveSearchAndVisibilityPrerequisites( string english, string chinese, string key )
    {
        var translated = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
        AssertSearchFindsRow( english, ConfiguratorText.English, key );
        AssertSearchFindsRow( chinese, translated, key );
        var structure = SettingsCatalog.Structure( ConfiguratorSections.Overlay, key );
        Assert.Equal( key.StartsWith( "zoom", StringComparison.Ordinal ) ? "showZoomPill" : "showStatusBar", structure.Requires );
        Assert.True( structure.RuntimeSeed );
    }

    private static void AssertSearchFindsRow( string query, ConfiguratorText text, string key )
    {
        var rows = SettingsSearch
            .Find( new( ), query, text )
            .SelectMany( group => group.Results );

        Assert.Contains( rows, result => result.Section == "overlay" && result.Key == key );
    }

}
