using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Services.Portals;
using SharpMarker.Services.Previews;

namespace SharpMarker.Configurator.Tests;

public sealed class AppearanceGalleryTests
{
    [AvaloniaFact]
    public async Task ChangingASourceSwatchRecomputesThePrintOverrideMarkerForThatRow( )
    {
        await SettingsWindowTests.With( ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, "renderProfiles" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_duplicate_print" ) );
            var source = AboutWindowTests.Find<ColorField>( window, "profile_0_0_from" );
            var target = AboutWindowTests.Find<ColorField>( window, "profile_0_0_to" );
            SettingsWindowTests.Type( source.HexBox, "#FEFEFE" );
            SettingsWindowTests.Type( target.HexBox, "#123456" );
            Assert.Equal( "#FEFEFE", document.Config.RenderProfiles.Profiles[0].Mappings[0].From );
            Assert.True( AboutWindowTests.Find<TextBlock>( window, "profile_0_0_to_modified" ).IsVisible );
            Assert.Equal( 1, target.Opacity );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_resetOverrides" ) );
            Assert.False( AboutWindowTests.Find<TextBlock>( window, "profile_0_0_to_modified" ).IsVisible );
            Assert.Equal( "#000000", document.Config.RenderProfiles.Profiles[0].Mappings[0].To );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_0_remove" ) );
            SettingsWindowTests.Type( AboutWindowTests.Find<ColorField>( window, "profile_0_1_to" ).HexBox, "#123456" );
            Assert.Equal( "#123456", document.Config.RenderProfiles.Profiles[0].Mappings[0].To );
            Assert.True( AboutWindowTests.Find<TextBlock>( window, "profile_0_1_to_modified" ).IsVisible );

            return Task.CompletedTask;
        }, section: "renderProfiles" );
    }

    [AvaloniaFact]
    public async Task ThemeCardsAndAccentChoicesEditTheDraftAndAutoPreviewsFollowThePortal( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, "ui" );
            window.ApplyDesktopAppearance( new( true, "#0088CC" ) );
            var light = AboutWindowTests.Find<Button>( window, "ui_theme_card_Light" );
            AboutWindowTests.Click( light );
            Assert.Equal( UiTheme.Light, document.Config.Ui.Theme );
            Assert.Contains( "in use", (( TextBlock ) (( StackPanel ) light.Content!).Children[1]).Text, StringComparison.Ordinal );
            var accent = AboutWindowTests.Find<ComboBox>( window, "ui_accent" );
            accent.SelectedIndex = 1;
            Assert.Equal( "desktop", document.Config.Ui.Accent );
            accent.SelectedIndex = 2;
            var field = AboutWindowTests.Find<ColorField>( window, "ui_accent" );
            SettingsWindowTests.Type( field.HexBox, "#0088CC" );
            Assert.Equal( "#0088CC", document.Config.Ui.Accent );
            Assert.True( await document.SaveAsync( ) );
            Assert.True( await document.ReloadAsync( ) );
            Assert.Equal( "#0088CC", document.Config.Ui.Accent );
        }, section: "ui" );
    }

    [AvaloniaFact]
    public async Task PrintCopiesExposeSwatchesAndOverridesSaveExactMappingsAndCanBeResetDeletedAndUndone( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            EditorTests.SelectSection( window, "renderProfiles" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_duplicate_print" ) );
            var profile = Assert.Single( document.Config.RenderProfiles.Profiles );
            Assert.Equal( "print-copy", profile.Id );
            Assert.NotEmpty( profile.Mappings );
            var initial = profile.Mappings[0];
            var target = AboutWindowTests.Find<ColorField>( window, "profile_0_0_to" );
            Assert.Equal( 0.55, target.Opacity );
            SettingsWindowTests.Type( target.HexBox, "#123456" );
            Assert.Equal( 1, target.Opacity );
            Assert.True( AboutWindowTests.Find<TextBlock>( window, "profile_0_0_to_modified" ).IsVisible );
            Assert.Equal( "#123456", document.Config.RenderProfiles.Profiles[0].Mappings[0].To );
            Assert.True( await document.SaveAsync( ) );
            Assert.True( await document.ReloadAsync( ) );

            // The window rebuilds its pages after a reload takes the file; the page built before the reload no longer edits.
            window.Rebuild( );
            Assert.Equal( "#123456", document.Config.RenderProfiles.Profiles[0].Mappings[0].To );

            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_resetOverrides" ) );
            Assert.Equal( initial, document.Config.RenderProfiles.Profiles[0].Mappings[0] );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_remove" ) );
            Assert.Single( document.Config.RenderProfiles.Profiles );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_remove_confirm" ) );
            Assert.Empty( document.Config.RenderProfiles.Profiles );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0__undo" ) );
            Assert.Equal( initial, Assert.Single( document.Config.RenderProfiles.Profiles ).Mappings[0] );
        }, section: "renderProfiles" );
    }
}
