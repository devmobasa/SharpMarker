using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.DesktopPreview.Tests;

/// <summary>The panel's recovery, file and settings messages follow the profile's language instead of staying English.</summary>
public sealed class HostTextLanguageTests
{
    [AvaloniaFact]
    public async Task RecoveryAndDrawingStatusFollowTheProfileLanguage( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        var config = PreviewProfile.DefaultConfig;
        var chinese = config with { Ui = config.Ui with { Language = UiLanguageNames.SimplifiedChinese } };
        new PreviewProfile( directory.Root ).PrepareConfig( chinese )( );

        using var session = new PreviewSession( );
        var panel = PanelTestFactory.Create( windowed: true, ( ) => { }, session, settingsPath: directory.File( "settings.json" ), windowedSample: false );
        IPreviewRecoveryHost host = panel;

        try
        {
            await panel.InitializeRecoveryAsync( );

            Assert.Equal( "自动恢复已就绪。", host.RecoveryStatus );
            Assert.StartsWith( "未命名的绘图 · ", panel.DrawingStatus );
        }
        finally
        {
            await panel.CloseRecoveryAsync( );
            panel.Dispose( );
            await panel.SettingsSaved;
            panel.Close( );
        }
    }

    [Fact]
    public void ADamagedSettingsFileIsReportedInEitherLanguage( )
    {
        using var directory = new PreviewTemporaryDirectory( );
        File.WriteAllText( directory.File( "ui.json" ), "{broken" );

        var problem = Assert.Single( new PreviewProfile( directory.Root ).Load( ).Problems );

        Assert.StartsWith( "ui.json could not be used", problem( UiText.English ), StringComparison.Ordinal );
        Assert.Contains( "(not valid JSON)", problem( UiText.English ), StringComparison.Ordinal );
        Assert.StartsWith( "无法使用 ui.json", problem( UiText.SimplifiedChinese ), StringComparison.Ordinal );
    }

    [Fact]
    public async Task AFailedSettingsWriteNamesTheSettingInEitherLanguage( )
    {
        List<PreviewNotice> notices = [];
        var queue = new PreviewSettingsQueue( ( notice, _ ) => notices.Add( notice ) );

        queue.Save( HostSetting.Toolbar, ( ) => throw new PreviewNoticeException( static text => text.HostProfile.FileKept( "ui.json" ) ) );
        await queue.Saved;

        var notice = Assert.Single( notices );
        Assert.Equal( "Could not save the toolbar. ui.json is kept unchanged; fix or remove it to save again.", notice( UiText.English ) );
        Assert.Equal( "无法保存工具栏。ui.json 保持不变；请修复或删除该文件后再保存。", notice( UiText.SimplifiedChinese ) );
    }
}
