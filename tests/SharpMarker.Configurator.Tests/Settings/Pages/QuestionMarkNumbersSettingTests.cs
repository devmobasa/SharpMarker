using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator.Tests;

public sealed class QuestionMarkNumbersSettingTests
{
    private const string Section = "daemon";

    private const string Key = "showQuestionMarkNumbers";

    [AvaloniaTheory]
    [InlineData( false, "Show mark numbers on screen questions", "mark numbers",
        "Number marks on the question canvas. The saved image shows the numbers assigned to marks." )]
    [InlineData( true, "显示屏幕标注编号", "屏幕标注编号", "在屏幕标注画布上显示编号。保存的图像会显示已分配的编号。" )]
    public async Task TheSwitchIsSearchableAndSavesInBothLanguages( bool chinese, string label, string query, string description )
    {
        var text = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : ConfiguratorText.English;

        await SettingsScreenshotTests.Render( $"question-live-mark-numbers-setting-{text.Language}", async ( window, document ) =>
        {
            var setting = SettingsCatalog.Setting( Section, Key, text );
            Assert.Equal( label, SettingsCatalog.Caption( Key, text ) );
            Assert.Equal( description, setting.Description );

            SettingsSearchWindowTests.Search( window, query );
            var result = SearchResultsView.ResultName( SearchKind.Setting, Section, Key );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, result ) );

            var field = AboutWindowTests.Find<CheckBox>( window, FieldNames.Of( Section, Key ) );
            Assert.True( field.IsChecked );
            field.IsChecked = false;
            Assert.True( await document.SaveAsync( ) );
            Assert.False( document.Config.Daemon.ShowQuestionMarkNumbers );
            Assert.False( field.IsChecked );

            field.IsChecked = true;
            Assert.True( await document.SaveAsync( ) );
            PageScroll.BringIntoView( field );
            await AboutWindowTests.Settle( );
        }, text: text );
    }
}
