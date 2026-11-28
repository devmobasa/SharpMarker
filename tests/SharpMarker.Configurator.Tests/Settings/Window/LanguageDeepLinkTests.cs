using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class LanguageDeepLinkTests
{
    [AvaloniaTheory]
    [InlineData( false, "ui.language", "ui_language" )]
    [InlineData( true, "ui.language", "ui_language" )]
    [InlineData( null, "ui.language", "ui_language" )]
    [InlineData( null, "overlay.onboardingHints", "overlay_onboardingHints" )]
    [InlineData( false, "overlay.onboardingHints", "overlay_onboardingHints" )]
    [InlineData( null, "inputHud.enabled", "inputHud_enabled" )]
    [InlineData( false, "clickHighlight.enabled", "clickHighlight_enabled" )]
    public async Task ParsedFieldTargetsFocusAndRevealTheStableRow( bool? pseudo, string value, string name )
    {
        var launch = Assert.IsType<CompanionLaunch.Editor>( CompanionLaunch.Parse(
            ["--owner-pipe", "--config", "settings with spaces.json", "--field", value, "--ui-language", UiLanguageNames.English], null ) );

        Assert.Equal( "settings with spaces.json", launch.ConfigPath );
        Assert.Equal( "en", launch.Language );
        var text = ConfiguratorTestText.ForScenario( pseudo );
        await SettingsWindowTests.WithText( text, async ( window, _, _ ) =>
        {
            await AboutWindowTests.Settle( );
            var field = AboutWindowTests.Find<Control>( window, name );
            Assert.Same( field, window.FocusManager!.GetFocusedElement( ) );
            var page = AboutWindowTests.Find<ScrollViewer>( window, EditorNames.SettingsPage );
            var point = field.TranslatePoint( default, page )!.Value;
            Assert.True( new Rect( page.Bounds.Size ).Contains( new Rect( point, field.Bounds.Size ) ) );
            if ( value == "ui.language" )
            {
                var recoveryTitle = pseudo is null ? "语言 / Language" : "Language / 语言";
                Assert.Contains( window.GetVisualDescendants( ).OfType<TextBlock>( ),
                    block => block.Text?.Contains( recoveryTitle, StringComparison.Ordinal ) == true );
                Assert.IsType<ComboBox>( field ).SelectedIndex = 1;
                window.UpdateLayout( );
                Assert.Contains( window.GetVisualDescendants( ).OfType<TextBlock>( ), block => block.Text == "English" );
            }
        }, section: launch.Section, field: launch.Field, minimum: true );
    }

    [Theory]
    [InlineData( "--field" )]
    [InlineData( "--field", "ui.missing" )]
    [InlineData( "--field", "missing.language" )]
    [InlineData( "--field", "ui.language.extra" )]
    [InlineData( "--field", "schemaVersion" )]
    [InlineData( "--field", "ui.language", "--field", "ui.language" )]
    [InlineData( "--field", "ui.language", "--section", "drawing" )]
    [InlineData( "--field", "ui.language", "--search", "language" )]
    [InlineData( "--about", "--field", "ui.language" )]
    [InlineData( "--pick-png", "--field", "ui.language" )]
    public void InvalidOrAmbiguousFieldLaunchesAreRejected( params string[] arguments )
    {
        Assert.IsType<CompanionLaunch.Invalid>( CompanionLaunch.Parse( arguments, null ) );
    }

    [Theory]
    [InlineData( "language" )]
    [InlineData( "locale" )]
    [InlineData( "chinese" )]
    [InlineData( "中文" )]
    [InlineData( "语言" )]
    [InlineData( "简体中文" )]
    [InlineData( "体中文" )]
    public void KeybindingSearchFindsAllRecoveryAliasesIncludingMidPhraseHan( string query )
    {
        Assert.Contains( new KeybindingEditor( new AppConfig( ) ).Query( KeybindingFilter.All, query, ConfiguratorText.English.Commands ),
            entry => entry.Command.Id.Value == "app.interface-language" );
        Assert.Contains( SettingsSearch.Find( new AppConfig( ), query, ConfiguratorText.English ).SelectMany( group => group.Results ),
            result => result is { Kind: SearchKind.Command, Key: "app.interface-language" } );
    }
}
