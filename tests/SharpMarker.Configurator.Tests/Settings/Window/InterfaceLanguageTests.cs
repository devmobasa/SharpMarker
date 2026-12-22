using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

public sealed class InterfaceLanguageTests
{
    [Theory]
    [InlineData( "zh_CN.UTF-8", "zh-CN" )]
    [InlineData( "zh_SG", "zh-CN" )]
    [InlineData( "zh-Hans", "zh-CN" )]
    [InlineData( "zh", "zh-CN" )]
    [InlineData( "zh_TW", "en" )]
    [InlineData( "zh_HK", "en" )]
    [InlineData( "de_DE", "en" )]
    [InlineData( "en_US", "en" )]
    [InlineData( "C", "en" )]
    public void ShippedCompanionSelectionIsCompleteAndHonoursLocaleAndOverride( string lang, string expected )
    {
        var selected = ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.Automatic, new( Lang: lang ) );
        Assert.Equal( expected, selected.Language );
        if ( expected == UiLanguageNames.SimplifiedChinese )
        {
            ChineseCatalogueAssertions.AllAreasAreChinese( selected );
        }

        Assert.Equal( "en",
            ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( Override: UiLanguageNames.English, Lang: lang ) ).Language );

        Assert.Equal( "zh-CN",
            ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.English, new( Override: UiLanguageNames.SimplifiedChinese, Lang: lang ) ).Language );
    }

    [AvaloniaFact]
    public async Task AnActiveOverrideIsExplainedWithoutReplacingTheSavedChoice( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Assert.Contains( window.GetVisualDescendants( ).OfType<TextBlock>( ),
                text => text.Text == "WAYSCRIBER_LANGUAGE is set to \"en\", so the saved choice does not apply while it is set." );
            Assert.Equal( "auto", document.Config.Ui.Language );
            await Task.CompletedTask;
        }, section: "ui", languageEnvironment: new UiLanguageEnvironment( Override: UiLanguageNames.English ) );
    }

    private static ConfiguratorText Pseudo( ) => ConfiguratorTestText.Pseudo( );

    [AvaloniaFact]
    public async Task ChangingTheSavedChoiceWithoutChangingTheResolvedLanguageRebuildsNothing( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var shell = window.Content;
            var field = AboutWindowTests.Find<ComboBox>( window, "ui_language" );
            field.SelectedIndex = 1;
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Save ) );
            await PresetsTestHost.UntilAsync( ( ) => EditorTests.Sections( window ).IsEnabled && !document.Dirty );
            Assert.Equal( "en", document.Config.Ui.Language );
            Assert.Same( shell, window.Content );
            Assert.Same( field, AboutWindowTests.Find<ComboBox>( window, "ui_language" ) );
        }, section: "ui", languages: ConfiguratorTestText.SwitchLanguages( Pseudo( ) ) );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ACompleteSaveResolvesThroughTheWindowOwnerAndAboutRetainsItsOpeningSnapshot( bool chinese )
    {
        var pseudo = chinese ? ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) ) : Pseudo( );
        var languages = new ConfiguratorLanguages( new Dictionary<string, Func<ConfiguratorText>>
        {
            [UiLanguageNames.English] = ( ) => ConfiguratorText.English,
            [UiLanguageNames.SimplifiedChinese] = ( ) => pseudo
        } );

        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.About ) );
            var about = Assert.IsType<AboutWindow>( Assert.Single( window.OwnedWindows ) );
            document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.SimplifiedChinese } } );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Save ) );
            await PresetsTestHost.UntilAsync( ( ) => EditorTests.Sections( window ).IsEnabled && !document.Dirty );
            Assert.Equal( chinese ? "界面" : "[!! Interface !!]", AboutWindowTests.Find<TextBlock>( window, EditorNames.PageTitle ).Text );
            Assert.Equal( "About Wayscriber", about.Title );
            about.Close( );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.About ) );
            var reopened = Assert.IsType<AboutWindow>( Assert.Single( window.OwnedWindows ) );
            Assert.Equal( chinese ? "关于 Wayscriber" : "[!! About Wayscriber !!]", reopened.Title );
            document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.English } } );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Save ) );
            await PresetsTestHost.UntilAsync( ( ) => EditorTests.Sections( window ).IsEnabled && !document.Dirty );
            Assert.Equal( "Interface", AboutWindowTests.Find<TextBlock>( window, EditorNames.PageTitle ).Text );
            Assert.Equal( chinese ? "关于 Wayscriber" : "[!! About Wayscriber !!]", reopened.Title );
            reopened.Close( );
        }, section: "ui", languages: chinese ? ConfiguratorLanguages.Shipped : languages );
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task OpenPickersKeepTheirSnapshotAcrossSaveAndReopeningResolvesTheSavedLanguage( bool session )
    {
        var languages = ConfiguratorTestText.SwitchLanguages( Pseudo( ) );
        var environment = new UiLanguageEnvironment( );
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            var initialText = languages.Resolve( document.Config.Ui.Language, environment );
            var picker = new PickerApp( new PickerOwner( ), session, initialText ).CreateWindow( );
            picker.Show( );
            try
            {
                document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.SimplifiedChinese } } );
                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Save ) );
                await PresetsTestHost.UntilAsync( ( ) => window.Title == "[!! Wayscriber · Settings !!]" );
                Assert.False( document.Dirty );
                var englishTitle = session ? "Wayscriber session picker" : "Wayscriber PNG picker";
                Assert.Equal( englishTitle, picker.Title );
                var selectedText = languages.Resolve( document.Config.Ui.Language, environment );
                var reopened = new PickerApp( new PickerOwner( ), session, selectedText ).CreateWindow( );
                reopened.Show( );
                try
                {
                    Assert.Equal( "[!! " + englishTitle + " !!]", reopened.Title );
                    document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.English } } );
                    AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, EditorNames.Save ) );
                    await PresetsTestHost.UntilAsync( ( ) => window.Title == "Wayscriber · Settings" );
                    Assert.False( document.Dirty );
                    Assert.Equal( "[!! " + englishTitle + " !!]", reopened.Title );
                }
                finally
                {
                    reopened.Close( );
                }
            }
            finally
            {
                picker.Close( );
            }
        }, section: "ui", languages: languages, languageEnvironment: environment );
    }

    [Theory]
    [InlineData( "language" )]
    [InlineData( "locale" )]
    [InlineData( "语言" )]
    public void SearchFindsTheLanguageRowByItsStableIdentity( string query )
    {
        var groups = SettingsSearch.Find( new AppConfig( ), query, text: ConfiguratorText.English );
        Assert.Contains( groups.SelectMany( group => group.Results ), result =>
            result.Section == "ui" && result.Key == "language" && result.Kind == SearchKind.Setting );
    }

    [AvaloniaFact]
    public async Task InterfaceIsFirstOffersOnlyShippedChoicesAndDeepLinkFocusesLanguage( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            Assert.Equal( "Interface", AboutWindowTests.Find<TextBlock>( window, EditorNames.PageTitle ).Text );
            var field = AboutWindowTests.Find<ComboBox>( window, "ui_language" );
            Assert.Equal( 3, field.Items.Count );
            Assert.Equal( "ui_language", (window.FocusManager!.GetFocusedElement( ) as Control)?.Name );
            field.SelectedIndex = 1;
            Assert.Equal( "en", document.Config.Ui.Language );
            field.SelectedIndex = 0;
            Assert.Equal( "auto", document.Config.Ui.Language );
            await Task.CompletedTask;
        }, section: "ui", field: ConfiguratorFieldTarget.Language );
    }

    [AvaloniaFact]
    public async Task ASavedChineseChoiceStaysVisibleAndChoosingAutomaticWritesIt( )
    {
        await SettingsWindowTests.With( async ( window, document, _ ) =>
        {
            document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.SimplifiedChinese } } );
            window.Rebuild( );
            var field = AboutWindowTests.Find<ComboBox>( window, "ui_language" );
            Assert.Equal( 3, field.Items.Count );
            Assert.Equal( 2, field.SelectedIndex );
            field.SelectedIndex = 0;
            Assert.Equal( "auto", document.Config.Ui.Language );
            await Task.CompletedTask;
        }, section: "ui" );
    }

    [AvaloniaFact]
    public async Task SuccessfulSwitchKeepsAnInvalidLocalProfileDraftAndTheSelectedPage( )
    {
        var pseudo = Pseudo( );
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, "renderProfiles" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_add" ) );
            var field = AboutWindowTests.Find<TextBox>( window, "profile_0_id" );
            SettingsWindowTests.Type( field, "print" );
            Assert.Equal( "profile_1", document.Config.RenderProfiles.Profiles[0].Id );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_0_addMapping" ) );
            field.Focus( );
            document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.SimplifiedChinese } } );
            await SwitchOverDrafts( window, document, pseudo );
            Assert.Equal( pseudo.Editor.WindowTitle, window.Title );
            var rebuilt = AboutWindowTests.Find<TextBox>( window, "profile_0_id" );
            Assert.Equal( "print", rebuilt.Text );
            Assert.Equal( "#FF0000", AboutWindowTests.Find<ColorField>( window, "profile_0_0_from" ).HexBox.Text );
            Assert.Same( rebuilt, window.FocusManager!.GetFocusedElement( ) );
            Assert.StartsWith( "[!! ", AboutWindowTests.Find<TextBlock>( window, "profile_0_problem" ).Text, StringComparison.Ordinal );
            Assert.Equal( "[!! Colour profiles !!]", AboutWindowTests.Find<TextBlock>( window, EditorNames.PageTitle ).Text );
            Assert.Equal( "profile_1", new ConfigurationStore( paths ).Load( ).Config.RenderProfiles.Profiles[0].Id );
            Assert.False( document.Dirty );
            document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.English } } );
            await SwitchOverDrafts( window, document, ConfiguratorText.English );
            Assert.Equal( "Wayscriber · Settings", window.Title );
            Assert.Equal( "print", AboutWindowTests.Find<TextBox>( window, "profile_0_id" ).Text );
            Assert.False( document.Dirty );
        }, languages: ConfiguratorTestText.SwitchLanguages( pseudo ) );
    }

    /// <summary>A profile that cannot be written refuses a save of the settings, so the document is saved and the window switched directly.</summary>
    private static async Task SwitchOverDrafts( EditorWindow window, ConfigurationDocument document, ConfiguratorText text )
    {
        Assert.True( await document.SaveAsync( ) );
        window.ApplyLanguage( text );
        await AboutWindowTests.Settle( );
    }

    [AvaloniaFact]
    public async Task EnglishFallbackRetainsGermanFormattingAndACatalogueCultureDoesNotChangeNumericContracts( )
    {
        var original = CultureInfo.CurrentCulture;
        var originalUi = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "de-DE" );
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo( "de-DE" );
            await SettingsWindowTests.With( async ( window, _, _ ) =>
            {
                Assert.Equal( "de-DE", CultureInfo.CurrentCulture.Name );
                EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
                var number = AboutWindowTests.Find<NumericUpDown>( window, "drawing_defaultThickness" );
                Assert.NotNull( number.NumberFormat );
                Assert.Equal( ",", number.NumberFormat.NumberDecimalSeparator );
                ConfiguratorLanguage.ApplyCulture( UiLanguageNames.SimplifiedChinese );
                Assert.Equal( "zh-CN", CultureInfo.CurrentCulture.Name );
                Assert.Equal( "zh-CN", CultureInfo.CurrentUICulture.Name );
                Assert.Equal( ",", number.NumberFormat.NumberDecimalSeparator );

                window.Rebuild( );
                EditorTests.SelectSection( window, ConfiguratorSections.Boards );
                var maximum = AboutWindowTests.Find<NumericUpDown>( window, "boards_maxCount" );
                Assert.Equal( ",", maximum.NumberFormat!.NumberDecimalSeparator );
                AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "add_board_template" ) );
                var spacing = AboutWindowTests.Find<NumericUpDown>( window, "template_0_spacing" );
                Assert.Equal( ",", spacing.NumberFormat!.NumberDecimalSeparator );
                await Task.CompletedTask;
            } );
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
            CultureInfo.CurrentUICulture = originalUi;
        }
    }
}
