using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Interface language continues inside the palette, lists each language by its own name, and applies the one chosen at once.</summary>
public sealed class PaletteLanguageTests
{
    [Fact]
    public void TheStepListsAutomaticAndEachLanguageWithTheCurrentOneMarked( )
    {
        var s = OpenStep( UiLanguageNames.SimplifiedChinese );

        Assert.Equal( ["自动", "English", "简体中文"], Labels( s ) );
        Assert.Equal( ["简体中文"], Current( s ) );
    }

    [Fact]
    public void ChoosingALanguageSavesItAndAsksTheApplicationToShowItNow( )
    {
        var s = OpenStep( UiLanguageNames.English );

        s
            .Key( TestKeys.Down )
            .Key( TestKeys.Down )
            .Key( TestKeys.Enter );

        Assert.Equal( "zh-CN", Assert.Single( s.Effects.OfType<SaveConfiguration>( ) ).Config.Ui.Language );
        Assert.Equal( "zh-CN", Assert.Single( s.Effects.OfType<ChangeInterfaceLanguage>( ) ).Config.Ui.Language );
        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
    }

    [Fact]
    public void ChoosingTheCurrentLanguageChangesNothing( )
    {
        var s = OpenStep( UiLanguageNames.English );

        s.Key( TestKeys.Enter );

        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );
        Assert.Empty( s.Effects.OfType<ChangeInterfaceLanguage>( ) );
    }

    [Fact]
    public void CtrlCommaStillOpensTheSettingAndTheCommandAloneStillOpensSettings( )
    {
        var fromStep = OpenStep( UiLanguageNames.English );
        fromStep.Key( TestKeys.CtrlComma );
        Assert.Contains( fromStep.Effects, effect => effect is LaunchConfigurator );

        var fromCommand = Scenario
            .Start( )
            .Command( CommandNames.OpenInterfaceLanguage );

        Assert.Contains( fromCommand.Effects, effect => effect is LaunchConfigurator );
    }

    private static Scenario OpenStep( string language )
    {
        var config = new AppConfig { Overlay = new( ) { AnimatePalette = false }, Ui = new( ) { Language = language } };
        var words = language == UiLanguageNames.English ? "Interface language" : "界面语言";

        return Scenario
            .Start( config, uiText: language == UiLanguageNames.English ? UiText.English : UiText.SimplifiedChinese, size: new( 1920, 1080 ) )
            .Command( CommandNames.OpenCommandPalette )
            .Text( words )
            .Key( TestKeys.Enter );
    }

    private static IEnumerable<WidgetVisual> Rows( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == TestNodeNames.PaletteRow )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .Where( visual => visual.Kind == WidgetKinds.Command );

    private static string[] Labels( Scenario s ) => [.. Rows( s ).Select( visual => visual.Label )];

    private static string[] Current( Scenario s ) =>
    [
        .. Rows( s )
            .Where( visual => visual.Checked == true )
            .Select( visual => visual.Label )
    ];
}
