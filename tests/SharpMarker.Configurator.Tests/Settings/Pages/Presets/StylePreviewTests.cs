using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator.Tests;

/// <summary>Draft delivery, frame coalescing, navigation and bitmap lifetime through real Settings controls.</summary>
public sealed partial class StylePreviewTests
{
    [AvaloniaFact]
    public async Task ARealEditBurstPaintsOnceAndDiscardRestoresTheOriginalPixels( )
    {
        await PresetsTestHost.Run( async host =>
        {
            await Settle( host );
            var preview = DrawingImage( host );
            var original = Bytes( preview );
            var bitmap = preview.Source;
            var count = preview.RenderCount;
            host.Find<NumericUpDown>( FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) ).Value = 12;
            host.Find<ComboBox>( FieldNames.Of( SettingsCatalogNames.Drawing, "defaultColor" ) ).SelectedItem = "black";
            host.Find<ComboBox>( FieldNames.Of( SettingsCatalogNames.Drawing, "strokeHalo" ) ).SelectedItem = "off";
            host.Find<Slider>( FieldNames.Of( SettingsCatalogNames.Drawing, "smoothingPasses" ) ).Value = 4;
            Assert.Equal( count, preview.RenderCount );
            await Settle( host );

            Assert.Equal( count + 1, preview.RenderCount );
            Assert.NotEqual( original, Bytes( preview ) );
            Assert.Same( bitmap, preview.Source );
            Assert.True( host.Find<Border>( StylePreviewNames.Warning( StylePreviewBoard.Blackboard ) ).IsVisible );
            Assert.Contains( "black pen 12 px", AutomationProperties.GetName( preview ) );
            host.Click( EditorNames.Discard );
            host.Click( EditorNames.Discard + ConfirmAction.ConfirmSuffix );
            await PresetsTestHost.UntilAsync( ( ) => Equals(
                host.Find<ComboBox>( FieldNames.Of( SettingsCatalogNames.Drawing, "defaultColor" ) ).SelectedItem, "red" ) );

            await Settle( host );
            Assert.Equal( original, Bytes( DrawingImage( host ) ) );
        }, section: SettingsCatalogNames.Drawing );
    }

    [AvaloniaTheory]
    [InlineData( "defaultThickness" )]
    [InlineData( "defaultColor" )]
    [InlineData( "strokeHalo" )]
    [InlineData( "smoothingPasses" )]
    public async Task EachPaintedDraftValueIndependentlyInvalidatesThePreview( string key )
    {
        await PresetsTestHost.Run( async host =>
        {
            await Settle( host );
            var preview = DrawingImage( host );
            var original = Bytes( preview );
            switch ( key )
            {
                case "defaultThickness":
                    host.Find<NumericUpDown>( FieldNames.Of( SettingsCatalogNames.Drawing, key ) ).Value = 13;

                    break;
                case "defaultColor":
                    host.Find<ComboBox>( FieldNames.Of( SettingsCatalogNames.Drawing, key ) ).SelectedItem = "blue";

                    break;
                case "strokeHalo":
                    host.Find<ComboBox>( FieldNames.Of( SettingsCatalogNames.Drawing, key ) ).SelectedItem = "on";

                    break;
                case "smoothingPasses":
                    host.Find<Slider>( FieldNames.Of( SettingsCatalogNames.Drawing, key ) ).Value = 4;

                    break;
            }

            await Settle( host );
            Assert.NotEqual( original, Bytes( preview ) );
        }, section: SettingsCatalogNames.Drawing );
    }

    [AvaloniaFact]
    public async Task BackgroundChoiceUsesKeyboardAndSurvivesARebuildAndTheHaloClearsTheWarning( )
    {
        var config = new AppConfig { Drawing = new( ) { DefaultColor = "black", StrokeHalo = StrokeHalo.Off } };
        await PresetsTestHost.Run( async host =>
        {
            await Settle( host );
            var dark = host.Find<StylePreviewImage>( StylePreviewNames.Image( StylePreviewBoard.Blackboard ) );
            Assert.True( host.Find<Border>( StylePreviewNames.Warning( StylePreviewBoard.Blackboard ) ).IsVisible );
            var button = host.Find<ToggleButton>( StylePreviewNames.Segment( StylePreviewBackground.Blackboard ) );
            Assert.True( button.Focus( ) );
            host.Window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, " " );
            host.Window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, " " );
            Assert.False( DrawingImage( host ).IsEffectivelyVisible );
            Assert.True( dark.IsEffectivelyVisible );
            host.Find<ComboBox>( FieldNames.Of( SettingsCatalogNames.Drawing, "strokeHalo" ) ).SelectedItem = "on";
            await Settle( host );
            Assert.False( host.Find<Border>( StylePreviewNames.Warning( StylePreviewBoard.Blackboard ) ).IsVisible );
            host.Window.Rebuild( );
            Assert.True( host.Find<ToggleButton>( StylePreviewNames.Segment( StylePreviewBackground.Blackboard ) ).IsChecked );
            Assert.False( DrawingImage( host ).IsEffectivelyVisible );
            host.Find<ToggleButton>( StylePreviewNames.Segment( StylePreviewBackground.Whiteboard ) ).RaiseEvent(
                new Avalonia.Interactivity.RoutedEventArgs( Button.ClickEvent ) );
            Assert.True( DrawingImage( host ).IsEffectivelyVisible );
            Assert.False( host.Find<StylePreviewImage>( StylePreviewNames.Image( StylePreviewBoard.Blackboard ) ).IsEffectivelyVisible );
        }, section: SettingsCatalogNames.Drawing, initialConfig: config );
    }

    [AvaloniaFact]
    public async Task HiddenDrawingDoesNotRenderAndShowingItPaintsTheLatestDraftAtTheWindowScale( )
    {
        await PresetsTestHost.Run( async host =>
        {
            await Settle( host );
            var preview = DrawingImage( host );
            var thickness = host.Find<NumericUpDown>( FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) );
            var count = preview.RenderCount;
            EditorTests.SelectSection( host.Window, ConfiguratorSections.Overlay );
            thickness.Value = 11;
            await Settle( host );
            Assert.Equal( count, preview.RenderCount );
            host.Window.SetRenderScaling( 2 );
            EditorTests.SelectSection( host.Window, SettingsCatalogNames.Drawing );
            host.Window.UpdateLayout( );
            await Settle( host );
            Assert.Equal( count + 1, preview.RenderCount );
            var bitmap = Assert.IsType<WriteableBitmap>( preview.Source );
            Assert.Equal( 352, bitmap.PixelSize.Height );
        }, section: SettingsCatalogNames.Drawing );
    }

    [AvaloniaTheory]
    [InlineData( "preview", false )]
    [InlineData( "sample", false )]
    [InlineData( "预览", true )]
    [InlineData( "示例", true )]
    public async Task SearchOpensAndSpotlightsThePreviewCard( string query, bool chinese )
    {
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;
        await PresetsTestHost.Run( async host =>
        {
            var clock = ManualSpotlightClock.Attach( host.Window );
            host.Type( EditorNames.SettingsSearch, query );
            host.Window.UpdateLayout( );
            host.Click( SearchResultsView.ResultName( SearchKind.Setting, SettingsCatalogNames.Drawing, "preview" ) );
            await Settle( host );
            var card = host.Find<Border>( StylePreviewNames.Card );
            Assert.True( card.IsEffectivelyVisible );
            Assert.True( card.IsFocused );
            clock.Advance( SpotlightTimeline.Arrival );
            Assert.True( RowSpotlight.IsShown( card ) );
        }, text: text );
    }

    [AvaloniaFact]
    public async Task SlotsAndNamedPresetsHaveRealSamplesEmptySlotsHavePlaceholdersAndRenamingDoesNotRepaint( )
    {
        await PresetsTestHost.Run( async host =>
        {
            await Settle( host );
            var prefix = PresetsNames.Scope( PresetsNames.SlotPrefix, 1 );
            var slot = host.Find<StylePreviewImage>( prefix + StylePreviewNames.StripSuffix );
            PageScroll.BringIntoView( slot );
            await Settle( host );
            var original = Bytes( slot );
            var count = slot.RenderCount;
            host.Find<Slider>( prefix + SlotCard.WidthSuffix ).Value = 12;
            host.Find<Slider>( prefix + SlotCard.OpacitySuffix ).Value = 60;
            await Settle( host );
            Assert.Equal( count + 1, slot.RenderCount );
            Assert.NotEqual( original, Bytes( slot ) );
            var placeholder = host.Find<Border>( PresetsNames.Scope( PresetsNames.SlotPrefix, 0 ) + StylePreviewNames.StripSuffix );
            Assert.Equal( "Empty", AutomationProperties.GetName( placeholder ) );
            var preset = host.Find<StylePreviewImage>( PresetsNames.Scope( PresetsNames.PresetPrefix, 0 ) + StylePreviewNames.StripSuffix );
            PageScroll.BringIntoView( preset );
            await Settle( host );
            Assert.NotNull( preset.Source );
            var namedCount = preset.RenderCount;
            host.Type( PresetsNames.PresetName( 0, PresetRow.NameSuffix ), "Renamed" );
            await Settle( host );
            Assert.Equal( namedCount, preset.RenderCount );
            host.Styles.Update( library => library with
            {
                Presets = library.Presets.SetItem( 0, library.Presets[0] with { Style = library.Presets[0].Style with { Width = 17 } } )
            } );
            host.Type( PresetsNames.PresetName( 0, PresetRow.NameSuffix ), "Changed" );
            await Settle( host );
            Assert.Equal( namedCount + 1, preset.RenderCount );
        }, seed: PresetsTestHost.Seeded( ) );
    }

    [AvaloniaTheory]
    [InlineData( 640, true )]
    [InlineData( 1100, false )]
    public async Task BoardsStackOnANarrowPageAndShareTheWidthOnAWidePage( int width, bool stacked )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Window.Width = width;
            await Settle( host );
            var light = DrawingImage( host );
            var dark = host.Find<StylePreviewImage>( StylePreviewNames.Image( StylePreviewBoard.Blackboard ) );
            var start = light.TranslatePoint( default, host.Window )!.Value;
            var end = dark.TranslatePoint( default, host.Window )!.Value;
            if ( stacked )
            {
                Assert.True( end.Y >= start.Y + light.Bounds.Height );
            }
            else
            {
                Assert.Equal( start.Y, end.Y );
                Assert.True( end.X >= start.X + light.Bounds.Width );
            }

            Assert.True( end.X + dark.Bounds.Width < host.Window.Bounds.Width );
        }, section: SettingsCatalogNames.Drawing );
    }

    private static StylePreviewImage DrawingImage( PresetsTestHost host ) =>
        host.Find<StylePreviewImage>( StylePreviewNames.Image( StylePreviewBoard.Whiteboard ) );

    private static async Task Settle( PresetsTestHost host )
    {
        host.Window.UpdateLayout( );
        await AboutWindowTests.Settle( );
        host.Window.UpdateLayout( );
        await AboutWindowTests.Settle( );
    }

    private static byte[] Bytes( StylePreviewImage image )
    {
        var bitmap = Assert.IsType<WriteableBitmap>( image.Source );
        using var pixels = bitmap.Lock( );
        var bytes = new byte[pixels.RowBytes * pixels.Size.Height];
        Marshal.Copy( pixels.Address, bytes, 0, bytes.Length );

        return bytes;
    }
}
