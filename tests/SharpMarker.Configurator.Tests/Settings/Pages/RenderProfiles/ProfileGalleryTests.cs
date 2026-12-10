using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Automation.Peers;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class ProfileGalleryTests
{
    [AvaloniaTheory]
    [InlineData( false, false, "profile_pick_print" )]
    [InlineData( true, false, "profile_pick_profile_0_" )]
    [InlineData( true, true, "profile_pick_profile_0_" )]
    public async Task ActiveProfileSearchFocusesAndSpotlightsTheSelectedCard( bool custom, bool expanded, string choiceName )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var profile = new RenderProfileConfig { Id = "ocean", Name = "Ocean", Mappings = [new( ) { From = "#FF4040", To = "#35C0E8" }] };
            var active = custom ? profile.Id : RenderProfileNames.Print;
            document.Update( config => config with { RenderProfiles = new RenderProfilesConfig { Active = active, Profiles = [profile] } } );
            window.Rebuild( );
            if ( expanded )
            {
                EditorTests.SelectSection( window, RenderProfileNames.Section );
                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_edit" ) );
            }

            SettingsSearchWindowTests.Search( window, "Active profile" );
            var result = SearchResultsView.ResultName( SearchKind.Setting, RenderProfileNames.Section, RenderProfileNames.ActiveKey );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, result ) );
            await AboutWindowTests.Settle( );

            var selected = AboutWindowTests.Find<RadioButton>( window, choiceName );
            var card = selected.GetVisualAncestors( ).OfType<Border>( ).First( );
            Assert.True( selected.IsChecked );
            Assert.True( selected.IsFocused );
            Assert.True( RowSpotlight.IsShown( card ) );
            Assert.True( AboutWindowTests.Find<ComboBox>( window, "renderProfiles_exportProfile" ).IsEffectivelyVisible );

            var layer = RowSpotlight.Of( window ).Layer;
            var hole = Assert.IsType<RoundedRect>( layer.Hole( ) ).Rect;
            var thumbnail = Assert.Single( card.GetVisualDescendants( ).OfType<StylePreviewImage>( ) );
            var swatches = Assert.Single( card.GetVisualDescendants( ).OfType<ColorSwatchStrip>( ) );
            Assert.True( hole.Contains( new Rect( thumbnail.TranslatePoint( default, layer )!.Value, thumbnail.Bounds.Size ) ) );
            Assert.True( hole.Contains( new Rect( swatches.TranslatePoint( default, layer )!.Value, swatches.Bounds.Size ) ) );

            if ( custom )
            {
                var state = expanded ? "colour-profile-search-spotlight-expanded" : "colour-profile-search-spotlight";
                await ScreenshotScales.CaptureAll( window, state );
            }
        } );
    }

    [AvaloniaFact]
    public async Task TheSameThumbnailRepaintsForThicknessAndKeepsItsPixelsForRenameAndReplay( )
    {
        var profile = new RenderProfileConfig { Id = "ocean", Name = "Ocean", Mappings = [new( ) { From = "#FF4040", To = "#35C0E8" }] };
        var config = new AppConfig { RenderProfiles = new( ) { Profiles = [profile] } };
        await PresetsTestHost.Run( async host =>
        {
            var preview = host.Find<StylePreviewImage>( "profile_preview_ocean" );
            PageScroll.BringIntoView( preview );
            await AboutWindowTests.Settle( );
            var before = preview.RenderCount;
            Assert.True( before > 0 );

            EditorTests.OpenSetting( host.Window, SettingsCatalogNames.Drawing, "defaultThickness" );
            host.Find<NumericUpDown>( "drawing_defaultThickness" ).Value = 16;
            EditorTests.SelectSection( host.Window, RenderProfileNames.Section );
            PageScroll.BringIntoView( preview );
            await AboutWindowTests.Settle( );

            Assert.Equal( 16, host.Document.Config.Drawing.DefaultThickness );
            Assert.Same( preview, host.Find<StylePreviewImage>( "profile_preview_ocean" ) );
            Assert.True( preview.RenderCount > before );
            var afterThickness = preview.RenderCount;

            EditorTests.OpenSetting( host.Window, SettingsCatalogNames.Drawing, "replayStepMs" );
            var replayPace = ReplayPaceLimits.DefaultMs + 1;
            host.Find<NumericUpDown>( "drawing_replayStepMs" ).Value = replayPace;
            EditorTests.SelectSection( host.Window, RenderProfileNames.Section );
            PageScroll.BringIntoView( preview );
            await AboutWindowTests.Settle( );

            Assert.Equal( replayPace, host.Document.Config.Drawing.ReplayStepMs );
            Assert.Equal( afterThickness, preview.RenderCount );

            host.Click( "profile_0_edit" );
            PageScroll.BringIntoView( preview );
            await AboutWindowTests.Settle( );
            var beforeRename = preview.RenderCount;

            host.Type( "profile_0_name", "Renamed Ocean" );
            await AboutWindowTests.Settle( );

            Assert.Equal( "Renamed Ocean", host.Document.Config.RenderProfiles.Profiles[0].Name );
            Assert.Equal( beforeRename, preview.RenderCount );
            await ScreenshotScales.CaptureAll( host.Window, "colour-profile-thumbnail-after-drawing-edit" );
        }, section: RenderProfileNames.Section, initialConfig: config );
    }

    [AvaloniaFact]
    public async Task ExistingProfileSwatchesFollowTheQuickColourDraft( )
    {
        await PresetsTestHost.Run( async host =>
        {
            var strip = host.Find<ColorSwatchStrip>( "profile_swatches_normal" );
            var first = Assert.IsType<Border>( strip.Children[0] );
            Assert.Equal( Color.Parse( "#FF4040" ), Assert.IsAssignableFrom<ISolidColorBrush>( first.Background ).Color );
            EditorTests.SelectSection( host.Window, ConfiguratorSections.Presets );

            host.TypeColor( PresetsNames.PaletteColor( 0, 0 ), "#123456" );
            EditorTests.SelectSection( host.Window, RenderProfileNames.Section );
            await AboutWindowTests.Settle( );

            Assert.Same( strip, host.Find<ColorSwatchStrip>( "profile_swatches_normal" ) );
            Assert.Same( first, strip.Children[0] );
            Assert.Equal( Color.Parse( "#123456" ), Assert.IsAssignableFrom<ISolidColorBrush>( first.Background ).Color );
            Assert.True( host.Styles.Dirty );

            strip.BringIntoView( );
            await ScreenshotScales.CaptureAll( host.Window, "colour-profile-swatches-after-palette-edit" );
        }, PresetsTestHost.Seeded( ), section: RenderProfileNames.Section );
    }

    [AvaloniaTheory]
    [InlineData( "Normal", ColorProfile.Normal )]
    [InlineData( "Print", ColorProfile.Print )]
    [InlineData( "HighContrast", ColorProfile.HighContrast )]
    public async Task TheFallbackCardsWriteTheExistingProfileTokens( string token, ColorProfile profile )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, "colorProfile" );
            var choice = AboutWindowTests.Find<RadioButton>( window, "overlay_colorProfile_" + token );

            new RadioButtonAutomationPeer( choice ).Select( );

            Assert.True( choice.IsChecked );
            Assert.Equal( profile, document.Config.Overlay.ColorProfile );
            Assert.True( await document.SaveAsync( ) );
            Assert.Equal( profile, new ConfigurationStore( paths ).Load( ).Config.Overlay.ColorProfile );
        }, section: ConfiguratorSections.Overlay );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ChoosingAProfileFromItsCardUpdatesTheActiveDraft( bool automation )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            var print = AboutWindowTests.Find<RadioButton>( window, "profile_pick_print" );
            print.BringIntoView( );
            window.UpdateLayout( );
            Assert.Contains( "Print", AutomationProperties.GetName( print ), StringComparison.Ordinal );

            if ( automation )
            {
                new RadioButtonAutomationPeer( print ).Select( );
            }
            else
            {
                Assert.True( print.Focus( NavigationMethod.Tab ) );
                window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
                window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
            }

            Assert.True( print.IsChecked );
            Assert.Equal( RenderProfileNames.Print, document.Config.RenderProfiles.Active );
            Assert.Null( document.SavedConfig.RenderProfiles.Active );
            Assert.True( await document.SaveAsync( ) );
            Assert.Equal( RenderProfileNames.Print, new ConfigurationStore( paths ).Load( ).Config.RenderProfiles.Active );
        }, section: RenderProfileNames.Section );
    }

    [AvaloniaFact]
    public async Task TheActiveCardFollowsAFallbackChangedOnAnotherPage( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Assert.True( AboutWindowTests.Find<RadioButton>( window, "profile_pick_normal" ).IsChecked );
            EditorTests.OpenSetting( window, ConfiguratorSections.Overlay, "colorProfile" );
            AboutWindowTests.SelectRadio( window, "overlay_colorProfile_Print" );

            EditorTests.SelectSection( window, RenderProfileNames.Section );

            Assert.True( AboutWindowTests.Find<RadioButton>( window, "profile_pick_print" ).IsChecked );
            Assert.Null( document.Config.RenderProfiles.Active );
            await Task.CompletedTask;
        }, section: RenderProfileNames.Section );
    }
}
