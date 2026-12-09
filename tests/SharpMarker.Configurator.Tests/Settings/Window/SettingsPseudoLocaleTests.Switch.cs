using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public partial class SettingsPseudoLocaleTests
{
    private const double ScrollProbeOffsetDips = 180;

    internal static ConfiguratorLanguages SwitchLanguages( ConfiguratorText pseudo ) => new(
        new Dictionary<string, Func<ConfiguratorText>>
        {
            [UiLanguageNames.English] = ( ) => ConfiguratorText.English,
            [UiLanguageNames.SimplifiedChinese] = ( ) => pseudo
        } );

    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task SuccessfulSwitchKeepsUnappliedKeybindingTextInItsTranslatedEditor( )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ) );
            var name = KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen );
            host.Type( name, "Nonsense" );
            host.Document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.SimplifiedChinese } } );
            host.Click( EditorNames.Save );
            await PresetsTestHost.UntilAsync( ( ) => host.Window.Title == SelectedText.Editor.WindowTitle );
            Assert.Equal( "Nonsense", host.Find<TextBox>( name ).Text );
            Assert.False( host.Document.Dirty );
            Assert.False( host.Find<Button>( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) ).IsEnabled );
            Probe( host, "Unapplied keybinding text" );
        }, PresetsTestHost.Seeded( ), section: ConfiguratorSections.Keybindings, languages: SelectedLanguages );

        Verify( );
    }

    [AvaloniaTheory]
    [InlineData( "ui", null )]
    [InlineData( SettingsCatalogNames.Drawing, null )]
    [InlineData( SettingsCatalogNames.Drawing, "pen" )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task SuccessfulSaveRetextsTheWholeWindowAndKeepsNavigation( string section, string? query )
    {
        await PresetsTestHost.Run( async host =>
        {
            var scroll = host.Find<ScrollViewer>( EditorNames.SettingsPage );
            if ( section == SettingsCatalogNames.Drawing && query is null )
            {
                scroll.Offset = new Avalonia.Vector( 0, ScrollProbeOffsetDips );
                host.Window.UpdateLayout( );
                Assert.True( scroll.Offset.Y > 0 );
            }

            var offset = scroll.Offset;
            var shell = host.Window.Content;
            host.Document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.SimplifiedChinese } } );
            host.Click( EditorNames.Save );
            await PresetsTestHost.UntilAsync( ( ) => host.Window.Title == SelectedText.Editor.WindowTitle );
            Assert.NotSame( shell, host.Window.Content );
            Assert.Equal( offset, scroll.Offset );
            Assert.Equal( section, (( ListBoxItem ) EditorTests.Sections( host.Window ).SelectedItem!).Tag );
            Assert.Equal( query ?? "", host.Find<TextBox>( EditorNames.SettingsSearch ).Text ?? "" );
            Assert.Equal( SelectedText.Editor.Saved, host.Text( EditorNames.SaveState ) );
            Assert.False( host.Document.Dirty );
            Assert.Equal( AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting( host.Find<TextBlock>( EditorNames.SaveState ) ) );
            if ( section == "ui" )
            {
                Assert.Equal( "ui_language", (host.Window.FocusManager!.GetFocusedElement( ) as Control)?.Name );
                Assert.Equal( SelectedText.Interface.LanguageLabel, AutomationProperties.GetName( host.Find<ComboBox>( "ui_language" ) ) );
            }

            Probe( host, "After Save" );
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 8 } } );
            var translatedShell = host.Window.Content;
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => !host.Document.Dirty );
            Assert.Same( translatedShell, host.Window.Content );
            Assert.True( new ConfigurationStore( host.Paths ).Save( new AppConfig( ) ).Success );
            host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 9 } } );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Document.SaveConflict );
            Probe( host, "Conflict after switch" );
            host.Window.Close( );
            Probe( host, "Close prompt after switch" );
        }, PresetsTestHost.Seeded( ), section: section, search: query, languages: SelectedLanguages );

        Verify( );
    }

    [AvaloniaTheory]
    [InlineData( true )]
    [InlineData( false )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task ConflictOrPartialSaveKeepsTextAndRawDraftsUntilTheWholeBatchSucceeds( bool configConflict )
    {
        await PresetsTestHost.Run( async host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Mine" );
            host.Document.Update( config => config with { Ui = new UiConfig { Language = UiLanguageNames.SimplifiedChinese } } );
            if ( configConflict )
            {
                Assert.True( new ConfigurationStore( host.Paths ).Save( new AppConfig( ) ).Success );
            }
            else
            {
                Assert.True( host.Store.Save( host.Library with { Palettes = [host.Library.Palettes[0] with { Name = "Theirs" }] } ).Success );
            }

            var shell = host.Window.Content;
            var draft = host.Find<TextBox>( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => host.Document.SaveConflict || host.Styles.SaveConflict );
            Assert.Contains( configConflict ? "Saved styles.json." : "Saved config.json.", host.Text( EditorNames.SaveDetail ) );
            Assert.Equal( "Wayscriber · Settings", host.Window.Title );
            Assert.Same( shell, host.Window.Content );
            Assert.Same( draft, host.Find<TextBox>( draft.Name! ) );
            Assert.Equal( "Mine", draft.Text );
            Assert.Equal( "zh-CN", host.Document.Config.Ui.Language );
            host.Click( (configConflict ? EditorNames.Conflict : EditorNames.StylesConflict) + EditorNames.ReplaceSuffix );
            await PresetsTestHost.UntilAsync( ( ) => host.Window.Title == SelectedText.Editor.WindowTitle );
            Assert.False( host.Document.Dirty );
            Assert.False( host.Styles.Dirty );
            Probe( host, "Resolved batch" );
        }, PresetsTestHost.Seeded( ), section: ConfiguratorSections.Presets, languages: SelectedLanguages );

        Verify( );
    }
}
