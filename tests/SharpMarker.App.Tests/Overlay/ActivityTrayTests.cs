using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.App.Tests;

public sealed class ActivityTrayTests
{
    [Fact]
    public void ACoalescedChangeThatReturnsToThePublishedStateRetiresItsWakeDeadline( )
    {
        var s = Scenario.Start( );
        var model = new TrayMenuModel( );
        model.Capture( s.App, true, TrayText.English );
        model.Capture( s.App, false, TrayText.English );
        Assert.NotNull( model.LiveRefreshAt );
        model.Capture( s.App, true, TrayText.English );
        Assert.Null( model.LiveRefreshAt );
    }

    [Fact]
    public void FirstRowIsMutedAndLiveProgressIsPublishedAtMostOnceASecond( )
    {
        var s = Scenario.Start( );
        var model = new TrayMenuModel( );
        var first = model.Capture( s.App, true, TrayText.English ).Items[0];
        Assert.False( first.Enabled );
        Assert.Null( first.Action );
        Assert.Contains( "Drawing", first.Label, StringComparison.Ordinal );
        var job = s.App.State.Operations.Admit( OperationSlot.TextRecognition, UiText.English.Operations );
        s.Send( new OperationProgress( 0, job.Id, 3, 12 ) );
        Assert.Equal( first.Label, model.Capture( s.App, true, TrayText.English ).Items[0].Label );
        s.Advance( 1000 );
        var running = model.Capture( s.App, true, TrayText.English ).Items[0].Label;
        Assert.Contains( "Copy text from screen", running, StringComparison.Ordinal );
        Assert.Contains( "3/12", running, StringComparison.Ordinal );
        s.Send( new OperationProgress( 0, job.Id, 4, 12 ) );
        Assert.Equal( running, model.Capture( s.App, true, TrayText.English ).Items[0].Label );
    }

    [Fact]
    public void BothSurfacesNameTheActiveToolAndBoardAndFollowToolChanges( )
    {
        var s = Scenario.Start( ).Command( CommandNames.SwitchBoard, SharpMarker.Domain.BoardId.Whiteboard );
        var model = new TrayMenuModel( );

        AssertCaption( "Drawing · Pen · Whiteboard", model.Capture( s.App, true, TrayText.English ) );
        s.Command( CommandNames.EnterTextMode ).Advance( 1000 );

        AssertCaption( "Drawing · Text · Whiteboard", model.Capture( s.App, true, TrayText.English ) );

        s.Command( CommandNames.EnterStickyNoteMode ).Advance( 1000 );

        AssertCaption( "Drawing · Sticky note · Whiteboard", model.Capture( s.App, true, TrayText.English ) );
        Assert.Same( model.Capture( s.App, true, TrayText.English ), model.Capture( s.App, true, TrayText.English ) );
    }

    [Fact]
    public void ARecordingRemainsVisibleWhileHiddenAndSchedulesItsNextSecond( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.RecordScreen ).Key( TestKeys.Enter );
        var model = new TrayMenuModel( );

        AssertCaption( "Starting recording", model.Capture( s.App, true, TrayText.English ) );
        s.Complete( Assert.Single( s.Effects.OfType<StartScreenRecording>( ) ), new RecordingBegun( ) );
        s.Advance( 1000 );

        AssertCaption( "Recording 00:01", model.Capture( s.App, false, TrayText.English ) );
        Assert.NotNull( model.LiveRefreshAt );
        s.Advance( 71_000 );

        AssertCaption( "Recording 01:12", model.Capture( s.App, false, TrayText.English ) );
        Assert.NotNull( model.LiveRefreshAt );
    }

    [Fact]
    public void AShownFrozenOverlayUsesOneShortCaption( )
    {
        var s = Scenario.Start( ).Command( CommandNames.ToggleFreeze );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ),
            new FrozenCaptured( s.Scene.Id, new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );
        AssertCaption( "Frozen", new TrayMenuModel( ).Capture( s.App, true, TrayText.English ) );
    }

    [Fact]
    public void ChangingLanguageRelabelsTheRunningExportOnBothSurfaces( )
    {
        var s = Scenario.Start( );
        var model = new TrayMenuModel( );
        s.App.State.Operations.Admit( OperationSlot.Export, UiText.English.Operations );

        AssertCaption( "Image export · Running", model.Capture( s.App, true, TrayText.English ) );

        s.App.ApplyConfiguration( s.App.State.Config, UiText.SimplifiedChinese );
        var translated = model.Capture( s.App, true, new SimplifiedChineseTrayText( ) );

        AssertCaption( "导出图像 · 正在运行", translated );
    }

    [Fact]
    public void ChangingLanguageRefreshesBothSurfacesInTheSameSnapshot( )
    {
        var s = Scenario.Start( );
        var model = new TrayMenuModel( );
        model.Capture( s.App, false, TrayText.English );

        s.App.ApplyConfiguration( s.App.State.Config, UiText.SimplifiedChinese );
        var translated = model.Capture( s.App, false, new SimplifiedChineseTrayText( ) );

        AssertCaption( "隐藏 · Transparent · 页面 1/1 · Page 1", translated );
        Assert.Null( model.LiveRefreshAt );
    }

    private static void AssertCaption( string expected, SharpMarker.Services.Tray.TraySnapshot snapshot )
    {
        Assert.Equal( expected, snapshot.Items[0].Label );
        Assert.Equal( expected, snapshot.Description );
    }
}
