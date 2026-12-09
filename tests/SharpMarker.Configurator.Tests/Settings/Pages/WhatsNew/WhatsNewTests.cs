using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator.Tests;

public sealed class WhatsNewTests
{
    [Fact]
    public void EachReleaseEntryHasTwoTranslationsAndAnExactFieldLink( )
    {
        var english = new EnglishWhatsNewText( );
        var chinese = new SimplifiedChineseWhatsNewText( );

        Assert.InRange( WhatsNewText.Entries.Length, 3, 5 );
        foreach ( var entry in WhatsNewText.Entries )
        {
            var words = english.For( entry.Id );
            var translated = chinese.For( entry.Id );

            Assert.False( string.IsNullOrWhiteSpace( words.Title ) );
            Assert.False( string.IsNullOrWhiteSpace( words.Description ) );
            Assert.False( string.IsNullOrWhiteSpace( translated.Title ) );
            Assert.False( string.IsNullOrWhiteSpace( translated.Description ) );
            Assert.NotEqual( words.Title, translated.Title );
            Assert.NotEqual( words.Description, translated.Description );
            Assert.Equal( entry.Target, ConfiguratorFieldTarget.Parse( entry.Target.ToString( ) ) );
            Assert.True( WindowsPreviewSettings.SettingSupported( entry.Target.Section, entry.Target.Key ) );
        }
    }

    [AvaloniaTheory]
    [InlineData( false, false )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( true, true )]
    public async Task TheCardOpensAutomaticallyAndFromTheSidebarAndEachTryItSpotlightsItsField( bool chinese, bool light )
    {
        var text = ConfiguratorTestText.ForScenario( chinese ? null : false );
        var language = chinese ? "zh-CN" : "en";
        var theme = light ? "light" : "dark";
        var variant = light ? ThemeVariant.Light : ThemeVariant.Dark;
        var app = Application.Current!;
        var previous = app.RequestedThemeVariant;
        app.RequestedThemeVariant = variant;

        try
        {
            await OpenCard( text, language, theme, variant );
        }
        finally
        {
            app.RequestedThemeVariant = previous;
        }
    }

    private static Task OpenCard( ConfiguratorText text, string language, string theme, ThemeVariant variant ) =>
        SettingsWindowTests.WithText( text, async ( window, document, _ ) =>
        {
            var clock = ManualSpotlightClock.Attach( window );
            await document.LoadAsync( );
            window.AcceptLoaded( text, ConfiguratorSections.WhatsNew );
            window.IsEnabled = true;

            Assert.Equal( variant, window.ActualThemeVariant );
            Assert.Equal( text.Settings.Title( ConfiguratorSections.WhatsNew ), SettingsSearchWindowTests.PageTitle( window ) );
            await Capture( window, $"whats-new-{language}-{theme}" );

            EditorTests.SelectSection( window, UiLanguageNames.Section );
            EditorTests.SelectSection( window, ConfiguratorSections.WhatsNew );
            foreach ( var entry in WhatsNewText.Entries )
            {
                var button = AboutWindowTests.Find<Button>( window, WhatsNewPage.TryButtonName( entry.Id ) );

                button.Focus( NavigationMethod.Tab );
                window.KeyPress( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
                window.KeyRelease( Key.Space, RawInputModifiers.None, PhysicalKey.Space, null );
                window.UpdateLayout( );

                var row = Assert.Single( window.GetVisualDescendants( ).OfType<Border>( ), RowSpotlight.IsShown );
                var name = FieldNames.Reset( FieldNames.Of( entry.Target.Section, entry.Target.Key ) );
                Assert.Contains( row.GetVisualDescendants( ).OfType<Control>( ), control => control.Name == name );
                if ( entry.Target == ConfiguratorFieldTarget.Language )
                {
                    clock.Advance( SpotlightTimeline.Arrival );
                    Assert.Equal( SpotlightPhase.Holding, RowSpotlight.Of( window ).Phase );
                    await Capture( window, $"try-it-language-{language}-{theme}" );
                }

                EditorTests.SelectSection( window, ConfiguratorSections.WhatsNew );
            }

            var dismiss = AboutWindowTests.Find<Button>( window, WhatsNewPage.DismissName );
            AboutWindowTests.Click( dismiss );

            Assert.Equal( text.Interface.Title, SettingsSearchWindowTests.PageTitle( window ) );
            Assert.False( document.Dirty );
        }, loading: true );

    [Fact]
    public void TheExistingSectionArgumentCanOpenTheCard( )
    {
        var launch = CompanionLaunch.Parse( ["--section", "whats-new"], null );

        Assert.Equal( new CompanionLaunch.Editor( null, false, "whats-new" ), launch );
    }

    private static async Task Capture( Window window, string name )
    {
        window.UpdateLayout( );
        await AboutWindowTests.Settle( );

        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_SCREENSHOT_OUTPUT" ) is not { Length: > 0 } folder )
        {
            return;
        }

        AvaloniaHeadlessPlatform.ForceRenderTimerTick( 3 );
        using var frame = window.CaptureRenderedFrame( );
        Assert.NotNull( frame );

        Directory.CreateDirectory( folder );
        frame.Save( Path.Combine( folder, $"{name}.png" ), PngBitmapEncoderOptions.Default );
    }
}
