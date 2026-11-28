using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class SimplifiedChineseNoticeScenarioTests
{
    [Theory]
    [InlineData( CommandNames.Undo, "没有可撤销的操作" )]
    [InlineData( CommandNames.Redo, "没有可重做的操作" )]
    [InlineData( CommandNames.CropImage, "请选择一张图像" )]
    public void RefusedCommandsShowChineseReasons( string command, string expected )
    {
        var s = Scenario
            .Start( uiText: ChineseNotices( ) )
            .Command( command );

        Assert.Equal( expected, s.App.State.Notices.Text );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void SavedToastTranslatesItsActionsAndCopiesTheUnchangedPath( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ), uiText: ChineseNotices( ) )
            .Command( CommandNames.SaveCanvasPng );

        var request = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        var notice = new CaptureSavedNotice( LocalNames.SavedFile );
        s.Complete( request, new OperationMessage( notice, savedPath: LocalNames.SavedPath ) );

        var nodes = s.App.Build( );
        Assert.Contains( nodes, node => node.Payload is WidgetVisual { Label: "已保存 Page 2 原稿.png" } );
        Assert.Contains( nodes, node => node.Payload is WidgetVisual { Label: "复制路径" } );
        Assert.Contains( nodes, node => node.Payload is WidgetVisual { Label: "打开文件夹" } );
        var button = nodes.Single( node => node.Key.Owner == LocalNames.CopyPathOwner ).Bounds.Center;
        s
            .Press( button.X, button.Y )
            .Release( );

        var copy = Assert.Single( s.Effects.OfType<ClipboardWrite>( ) );
        Assert.Equal( LocalNames.SavedPath, copy.Text );
        s.Complete( copy, new OperationMessage( "" ) );
        Assert.Equal( "路径已复制", s.App.State.Notices.Text );
    }

    [Fact]
    public void AWorkerFailureReachesTheNoticeWithExternalDetailVerbatim( )
    {
        var s = Scenario
            .Start( uiText: ChineseNotices( ) )
            .Command( CommandNames.SaveCanvasPng );

        var request = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        s.Complete( request, new OperationFailure( new ScreenshotSaveFailedNotice( LocalNames.ExternalDetail ) ) );

        Assert.Equal( "无法保存截图：/tmp/Sharp Marker/Page 2 原稿.png: Permission denied (Ctrl+Shift+T)", s.App.State.Notices.Text );
    }

    [Fact]
    public void ImportKeepsThePersistedPageNameInsideItsChineseNotice( )
    {
        var s = Scenario
            .Start( uiText: ChineseNotices( ) )
            .Command( CommandNames.ImportImageScene );

        var request = Assert.Single( s.Effects.OfType<OpenFileDialog>( ) );
        var asset = new AssetInfo( new( new string( 'a', LocalNames.AssetIdLength ) ), "image/png", 1, 1, 1 );
        s.Complete( request, new ImportedImage( asset, new byte[] { 1 }, LocalNames.PageName ) );

        Assert.Equal( "Page 2 Whiteboard", s.Scene.Name );
        Assert.Equal( "已导入 Page 2 Whiteboard", s.App.State.Notices.Text );
    }

    [Fact]
    public void FreezeOffersTheLocalizedGoLiveButton( )
    {
        var s = Scenario
            .Start( uiText: ChineseNotices( ) )
            .Command( CommandNames.ToggleFreeze );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        var asset = new AssetId( new string( 'a', LocalNames.AssetIdLength ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( asset, true ), new byte[] { 1 } ) );

        Assert.Equal( "屏幕已冻结", ResultButtonTests.Message( s ) );
        ResultButtonTests.Click( s, "恢复实时画面" );
        Assert.Null( s.App.State.Viewport.Frozen );
    }

    [Fact]
    public void ChineseWarningsKeepTheOriginalAndDurabilityBoundariesExplicit( )
    {
        var text = ChineseNotices( );
        Assert.Equal( "遮盖样式：模糊 · 仅视觉效果", text.StyleNotices.RedactionStyle( RedactionMode.Blur ) );
        Assert.Equal( "遮盖样式：像素化 · 仅视觉效果", text.StyleNotices.RedactionStyle( RedactionMode.Pixelate ) );
        Assert.Equal( "脱敏副本已保存：Page 2 原稿.png · 原会话仍含未遮盖的像素", text.AppNotices.SanitizedCopySaved( LocalNames.SavedFile, null ) );
        Assert.Equal( "会话已保存，但目录刷新失败；无法确认持久性。", text.Workers.Messages[WorkerNoticeId.SessionDurabilityWarning] );
    }

    [Fact]
    public void SessionSummaryUsesTheExplicitChineseLocalDateAndSinglePluralForm( )
    {
        var text = new SimplifiedChineseSessionsText( );
        var saved = new DateTimeOffset( new DateTime( 2026, 10, 27, 9, 5, 0, DateTimeKind.Local ) );
        Assert.Equal( "1 页 · 已保存于 10月27日 09:05", text.Summary( 1, saved, null ) );
        Assert.Equal( "2 页 · 已保存于 10月27日 09:05 · 1 KiB 图像", text.Summary( 2, saved, 1024 ) );
        Assert.Equal( "2 页 · 尚未保存 · 1.5 MB 图像", text.Summary( 2, null, 1572864 ) );
    }

    [Theory]
    [InlineData( true, "1 页 · 已保存于 10月27日 09:05" )]
    [InlineData( false, "1 页 · 尚未保存" )]
    public void SessionPanelFormatsOffsetTimestampsInLocalTimeAndUnknownDatesInChinese( bool saved, string expected )
    {
        var local = new DateTimeOffset( new DateTime( 2026, 10, 27, 9, 5, 0, DateTimeKind.Local ) );
        DateTimeOffset? timestamp = saved ? local.ToOffset( TimeSpan.FromHours( 11 ) ) : null;
        var scenario = Scenario.Start( uiText: UiText.SimplifiedChinese );
        scenario.App.ConfigureSessions( new( "Saved session", SavedAtUtc: timestamp, FileOperationsAvailable: true ) );
        scenario.Command( CommandNames.OpenSessionPanel );
        Assert.Contains( scenario.App.Build( ), node => node.Payload is WidgetVisual { Label: var label } && label == expected );
    }

    private static UiText ChineseNotices( ) => UiText.SimplifiedChinese;

    private static class LocalNames
    {
        internal const string SavedFile = "Page 2 原稿.png";

        internal const string SavedPath = "/tmp/Sharp Marker/Page 2 原稿.png";

        internal const string ExternalDetail = "/tmp/Sharp Marker/Page 2 原稿.png: Permission denied (Ctrl+Shift+T)";

        internal const string PageName = "Page 2 Whiteboard";

        internal const string CopyPathOwner = "saved:copy";

        internal const int AssetIdLength = 64;
    }
}
