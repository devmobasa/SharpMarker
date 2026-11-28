using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Freeze this monitor: across several monitors only the toolbar's freezes, the others stay live, and the toolbar stays until the freeze
/// ends. A blur on the frozen monitor reads its pixels; a blur on a live monitor freezes every monitor first, and the frozen one keeps its
/// moment.
/// </summary>
public sealed class SeveralMonitorsFreezeOneTests
{
    private static readonly AssetId Toolbar = new( new string( 'a', 64 ) );

    private static readonly FrozenTile First = new( "DP-1", Toolbar, true, new( 0, 0, 960, 540 ) );

    private static readonly FrozenTile Second = new( "DP-2", new( new string( 'b', 64 ) ), true, new( 960, 0, 1920, 540 ) );

    /// <summary>Freeze this monitor on DP-1 of two monitors, completed with DP-1's pixels alone.</summary>
    private static Scenario FrozenAlone( Tool tool = Tool.Pen )
    {
        var initial = Session.Create( );
        var blurring = initial with { Tools = initial.Tools with { CurrentTool = tool, Redaction = new( RedactionMode.Blur ) } };
        var s = Scenario.Start( session: blurring, size: new( 960, 540 ) );
        s.App.DirectCapture = true;
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );
        s.Command( CommandNames.ToggleFreezeMonitor );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Toolbar, true ), new byte[] { 1 } ) );

        return s;
    }

    [Fact]
    public void OnlyTheToolbarsMonitorFreezesAndTheToolbarStaysUntilItGoesLive( )
    {
        var s = FrozenAlone( );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.True( capture is { EveryMonitor: false, RequireVerified: true } );
        Assert.Equal( Toolbar, s.App.State.Viewport.Frozen?.Asset );
        Assert.Equal( UiText.English.RuntimeNotices.MonitorFrozen, ResultButtonTests.Message( s ) );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleFreezeMonitor ) );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleFreeze ) );
        Assert.True( s.App.IsZoomedOrFrozen );
        Assert.False( s.App.CanFollowPointer );

        s.Command( CommandNames.ToggleFreezeMonitor );

        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.False( s.App.IsZoomedOrFrozen );
    }

    /// <summary>A stroke on a live monitor still draws there while the toolbar stays with the frozen one.</summary>
    [Fact]
    public void AStrokeOnALiveMonitorDrawsThereWhileTheToolbarStays( )
    {
        var s = FrozenAlone( );

        Assert.True( s.App.PressActsAcrossMonitors( MouseButton.Left, toolbarStays: true ) );

        s
            .Press( 1200, 300 )
            .Move( 1260, 320 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.Equal( Toolbar, s.App.State.Viewport.Frozen?.Asset );
    }

    [Fact]
    public void ABlurOnTheFrozenMonitorReadsItsPixelsWithoutAnotherFreeze( )
    {
        var s = FrozenAlone( Tool.Redaction );
        var freezes = s.Effects.OfType<CaptureBackground>( ).Count( );

        s
            .Press( 200, 200 )
            .Move( 320, 280 )
            .Release( );

        Assert.Equal( RedactionMode.Blur, Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) ).Mode );
        Assert.Equal( freezes, s.Effects.OfType<CaptureBackground>( ).Count( ) );
    }

    /// <summary>
    /// A blur on a live monitor needs its pixels: every monitor freezes, the toolbar's keeping the pixels it froze with, and the freeze is
    /// one of every monitor from then on, which follows the toolbar.
    /// </summary>
    [Fact]
    public void ABlurOnALiveMonitorFreezesEveryMonitorAndKeepsTheFrozenOnesMoment( )
    {
        var s = FrozenAlone( Tool.Redaction );

        s
            .Press( 1200, 200 )
            .Move( 1320, 280 )
            .Release( );

        var redaction = s
            .Effects.OfType<CaptureBackground>( )
            .Last( );

        Assert.True( redaction is { Redaction: true, EveryMonitor: true } );
        Assert.Equal( Toolbar, redaction.KeptAsset );

        var background = new FrozenBackground( Toolbar, true ) { Tiles = [First, Second] };
        s.Complete( redaction, new FrozenCaptured( s.Scene.Id, background, new byte[] { 1 } ) );

        Assert.Single( s.Scene.Shapes );
        Assert.Same( background, s.App.State.Viewport.Frozen );
        Assert.True( s.App.CanFollowPointer );

        s
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.RefreshZoomCapture );

        Assert.True( s
            .Effects.OfType<CaptureBackground>( )
            .Last( ) is { EveryMonitor: true, KeptAsset: null } );
    }

    /// <summary>A click that moves the toolbar to another monitor ends the freeze, as it ends a zoom: that monitor was never frozen.</summary>
    [Fact]
    public void TheToolbarMovingToALiveMonitorEndsTheFreeze( )
    {
        var s = FrozenAlone( );

        var moved = s.App.ResizeViewport( new( 960, 540 ), new( 960, 0 ), new MonitorPlace( Second.Output, Second.Area ) );

        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Single( moved.Effects.OfType<ClearFrozenAsset>( ) );

        s.Command( CommandNames.ToggleFreeze );

        Assert.True( s
            .Effects.OfType<CaptureBackground>( )
            .Last( ) is { EveryMonitor: true } );
    }

    /// <summary>Next monitor moves the toolbar across the showing while the toolbar's monitor is frozen alone, as a click elsewhere does.</summary>
    [Fact]
    public void NextMonitorMayMoveTheToolbarAwayFromTheFrozenMonitor( )
    {
        var s = FrozenAlone( );

        s.Command( CommandNames.FocusNextOutput );

        Assert.Single( s.Effects.OfType<FocusOutput>( ) );
    }

    /// <summary>
    /// A blur moved from the frozen monitor onto a live one waits for every monitor to freeze, and is deleted meanwhile: nothing is
    /// published, so the freeze of the toolbar's monitor alone stays as it was, and the next blur on a live monitor keeps its pixels again.
    /// </summary>
    [Fact]
    public void ABlurThatPublishesNothingLeavesTheFreezeOfThisMonitorAsItWas( )
    {
        var s = FrozenAlone( Tool.Redaction );
        s
            .Press( 880, 200 )
            .Move( 940, 260 )
            .Release( );

        s.Command( CommandNames.EnterSelectMode );
        s
            .Press( 910, 230 )
            .Move( 970, 230 )
            .Move( 1030, 230 )
            .Release( );

        var redaction = s
            .Effects.OfType<CaptureBackground>( )
            .Last( );

        Assert.Equal( Toolbar, redaction.KeptAsset );

        s.Key( TestKeys.Delete );
        var background = new FrozenBackground( Toolbar, true ) { Tiles = [First, Second] };
        s.Complete( redaction, new FrozenCaptured( s.Scene.Id, background, new byte[] { 1 } ) );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( new FrozenBackground( Toolbar, true ), s.App.State.Viewport.Frozen );
        Assert.False( s.App.CanFollowPointer );
    }

    /// <summary>On one monitor, Freeze this monitor is Freeze screen.</summary>
    [Fact]
    public void OnOneMonitorItIsFreezeScreen( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;

        s.Command( CommandNames.ToggleFreezeMonitor );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Toolbar, true ), new byte[] { 1 } ) );

        Assert.Equal( UiText.English.RuntimeNotices.ScreenFrozen, ResultButtonTests.Message( s ) );
    }
}
