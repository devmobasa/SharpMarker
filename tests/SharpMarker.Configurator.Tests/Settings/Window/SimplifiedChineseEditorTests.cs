using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SimplifiedChineseEditorTests
{
    internal static ConfiguratorText Text( ) => ConfiguratorText.English with
    {
        Companion = new SimplifiedChineseCompanionText( ),
        Editor = new SimplifiedChineseEditorText( ),
        Controls = new SimplifiedChineseControlsText( ),
        Boards = new SimplifiedChineseBoardsEditorText( ),
        Profiles = new SimplifiedChineseRenderProfilesText( ),
        Presets = new SimplifiedChinesePresetsText( ),
        ToolbarLayouts = new SimplifiedChineseToolbarLayoutsText( ),
        Documents = new SimplifiedChineseDocumentText( new EnglishConfigurationNoticesText( ) ),
        Keybindings = new SimplifiedChineseKeybindingsText( ),
        Background = new SimplifiedChineseBackgroundText( ),
        SavedSessions = new SimplifiedChineseSavedSessionsText( ),
        About = new SimplifiedChineseAboutText( )
    };

    [AvaloniaFact]
    public async Task FooterSavesFailuresConflictsAndClosePromptUseChineseAndKeepDraftNames( )
    {
        await PresetsTestHost.Run( async host =>
        {
            Assert.Equal( "Wayscriber · 设置", host.Window.Title );
            Assert.Equal( "所有更改已保存", host.Text( EditorNames.SaveState ) );
            Assert.Contains( host.Paths.Config, SelectedTextAssertions.Labels( host.Window ) );
            host.Type( "preset_0_name", "My Preset 名称" );
            Assert.Equal( "有未保存的更改", host.Text( EditorNames.SaveState ) );
            host.Window.Close( );
            Assert.True( host.Window.IsVisible );
            Assert.Contains( "关闭前保存？", host.Text( EditorNames.SaveNotice ), StringComparison.Ordinal );
            Assert.Equal( "继续编辑", host.Find<Button>( EditorNames.ContinueEditing ).Content );
            Assert.Equal( "放弃并关闭", host.Find<Button>( EditorNames.DiscardAndClose ).Content );
            Assert.Equal( "保存并关闭", host.Find<Button>( EditorNames.SaveAndClose ).Content );
            host.Click( EditorNames.ContinueEditing );
            host.Click( EditorNames.Save );
            await host.UntilIdleAsync( ( ) => !host.Styles.Dirty );
            Assert.Equal( "所有更改已保存", host.Text( EditorNames.SaveState ) );
            Assert.Equal( "My Preset 名称", host.Store.Load( ).Value!.Presets[0].Name );
            await FailedSave( host );
            await PartialSave( host );
        }, PresetsTestHost.Seeded( ), text: Text( ) );
    }

    private static async Task FailedSave( PresetsTestHost host )
    {
        Directory.CreateDirectory( host.Paths.Config );
        host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 18 } } );
        host.Click( EditorNames.Save );
        await host.UntilIdleAsync( ( ) => host.Document.StatusInfo.Kind == DocumentStatusKind.SaveFailed );
        Assert.Contains( "保存失败：", host.Text( EditorNames.SaveDetail ), StringComparison.Ordinal );
        Assert.Contains( "编辑已保留", host.Text( EditorNames.SaveDetail ), StringComparison.Ordinal );
        Assert.True( host.Document.Dirty );
        Assert.Equal( 18, host.Document.Config.Drawing.DefaultThickness );
        Directory.Delete( host.Paths.Config );
        Assert.True( await host.Document.SaveAsync( ) );
    }

    private static async Task PartialSave( PresetsTestHost host )
    {
        host.Type( "palette_0_name", "Saved Draft 名称" );
        host.Document.Update( config => config with { Drawing = config.Drawing with { DefaultThickness = 19 } } );
        Assert.True( host.Store.Save( host.Library with { Palettes = [host.Library.Palettes[0] with { Name = "External Name" }] } ).Success );
        host.Click( EditorNames.Save );
        await host.UntilIdleAsync( ( ) => host.Styles.SaveConflict );
        Assert.False( host.Document.Dirty );
        Assert.True( host.Styles.Dirty );
        Assert.Equal( "Saved Draft 名称", host.Find<TextBox>( "palette_0_name" ).Text );
        Assert.Equal( "预设与颜色加载后，磁盘上的文件已更改。", host.Text( EditorNames.SaveNotice ) );
        Assert.StartsWith( "预设与颜色 · 保存失败：", host.Text( EditorNames.SaveDetail ), StringComparison.Ordinal );
        Assert.Equal( "用我的版本替换文件", host.Find<Button>( EditorNames.StylesConflict + EditorNames.ReplaceSuffix ).Content );
    }

    [AvaloniaTheory]
    [InlineData( ConfiguratorSections.Boards, "add_board_template", "template_0_name" )]
    [InlineData( "renderProfiles", "profile_add", "profile_0_id" )]
    public async Task CardsShowChineseValidationAndKeepNames( string section, string add, string identity )
    {
        await SettingsWindowTests.WithText( Text( ), ( window, document, _ ) =>
        {
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, add ) );
            var field = AboutWindowTests.Find<TextBox>( window, identity );
            SettingsWindowTests.Type( field, "" );
            window.UpdateLayout( );
            if ( section == ConfiguratorSections.Boards )
            {
                Assert.Equal( "名称需要 1 到 64 个字符。修正前，模板保留上次可用的设置。", AutomationProperties.GetHelpText( field ) );
                SettingsWindowTests.Type( field, "Board Name 名称" );
                Assert.Equal( "Board Name 名称", document.Config.Boards.Templates[0].Name );
            }
            else
            {
                Assert.Equal( "选择非空标识，且不能为 normal、print 或 high-contrast", AboutWindowTests.Find<TextBlock>( window, "profile_0_problem" ).Text );
            }

            return Task.CompletedTask;
        }, section: section );
    }

    [AvaloniaFact]
    public async Task PresetValidationAndColourControlsUseChinese( )
    {
        await PresetsTestHost.Run( host =>
        {
            host.Type( "preset_0_name", "" );
            Assert.Equal( "请填写名称。", AutomationProperties.GetHelpText( host.Find<TextBox>( "preset_0_name" ) ) );
            Assert.Contains( "修正后才能保存", host.Text( EditorNames.SaveDetail ), StringComparison.Ordinal );
            var field = host.Find<ColorField>( PresetsNames.PaletteColor( 0, 0 ) );
            field.Popup.ShowAt( field );
            SettingsWindowTests.Type( field.HexBox, "#12" );
            host.Window.UpdateLayout( );
            Assert.Contains( "使用 #rrggbb 或 #rrggbbaa。", SelectedTextAssertions.Labels( ( Control ) field.Popup.Content! ) );
            Assert.Equal( "红色", AutomationProperties.GetName( field.Swatches[0] ) );
            field.Close( );

            return Task.CompletedTask;
        }, PresetsTestHost.Seeded( ), text: Text( ) );
    }
}
