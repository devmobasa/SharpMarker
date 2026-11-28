using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A freeze of every monitor: each other monitor's desktop in a tile of its own, which blurs and pixelates read there.</summary>
public sealed class SeveralMonitorsFreezeTests
{
    private static readonly AssetId Toolbar = new( new string( 'a', 64 ) );

    private static readonly FrozenTile Second = new( "DP-2", new( new string( 'b', 64 ) ), true, new( 1920, 0, 3840, 1080 ) );

    private static readonly FrozenTilePixels SecondPixels = new( Second.Asset, new RasterPixels( 1, 1, new byte[4] ) );

    private static Scenario BlurAcrossMonitors( )
    {
        var initial = Session.Create( );
        initial = initial with { Tools = initial.Tools with { CurrentTool = Tool.Redaction, Redaction = new( RedactionMode.Blur ) } };
        var s = Scenario.Start( session: initial );
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );

        return s;
    }

    [Fact]
    public void ABlurAcrossMonitorsIsDrawnOnceEveryMonitorIsFrozenAndTheirTilesAreInstalled( )
    {
        var s = BlurAcrossMonitors( );
        s
            .Press( 200, 200 )
            .Move( 320, 280 )
            .Release( );

        var background = new FrozenBackground( Toolbar, true ) { Tiles = [Second] };
        var captured = new FrozenCaptured( s.Scene.Id, background, new byte[] { 1 } ) { TilePixels = [SecondPixels] };
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), captured );

        Assert.Single( s.Scene.Shapes );
        Assert.Same( background, s.App.State.Viewport.Frozen );
        Assert.Equal( [SecondPixels], Assert.Single( s.Effects.OfType<InstallFrozenAsset>( ) ).Tiles );
    }

    /// <summary>
    /// The toolbar's monitor changes, as when it is unplugged, while a blur's freeze is under way: the freeze is canceled, and the blur is
    /// added as Secure rather than over pixels that no longer lie beneath it.
    /// </summary>
    [Fact]
    public void AViewportChangeDuringABlursFreezeAddsItAsSecure( )
    {
        var s = BlurAcrossMonitors( );
        s
            .Press( 200, 200 )
            .Move( 320, 280 )
            .Release( );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        var resized = s.App.ResizeViewport( new( 800, 600 ), new( 1920, 0 ) );

        Assert.Contains( resized.Effects.OfType<CancelOperation>( ), cancel => cancel.Operation == capture.Operation );
        var redaction = Assert.IsType<RedactionShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( RedactionMode.Secure, redaction.Mode );
    }

    [Fact]
    public void AZoomsFreezeOfTheToolbarsMonitorAloneDoesNotServeABlurAcrossMonitors( )
    {
        var s = BlurAcrossMonitors( );
        s.Move( 300, 300 ).Scroll( 3, Modifiers.Ctrl | Modifiers.Alt );

        var zoom = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.False( zoom.EveryMonitor );
        s.Complete( zoom, new FrozenCaptured( s.Scene.Id, new( Toolbar, true ), new byte[] { 1 } ) );

        s
            .Press( 200, 200 )
            .Move( 260, 260 )
            .Release( );

        var redaction = s
            .Effects.OfType<CaptureBackground>( )
            .Last( );

        Assert.True( redaction is { Redaction: true, EveryMonitor: true } );
    }

    [Fact]
    public void AnExplicitFreezeAcrossMonitorsFreezesEveryMonitor( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );

        s.Command( CommandNames.ToggleFreeze );

        Assert.True( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ) is { EveryMonitor: true, RequireVerified: true } );
    }

    [Fact]
    public void WhileEveryMonitorIsFrozenTheToolbarMayFollowAndAStrokeOnAnotherMonitorDrawsThere( )
    {
        var s = Scenario.Start( size: new( 960, 540 ) );
        s.App.DirectCapture = true;
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );
        s.Command( CommandNames.ToggleFreeze );

        var background = new FrozenBackground( Toolbar, true ) { Tiles = [Second] };
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, background, new byte[] { 1 } ) );

        Assert.True( s.App.CanFollowPointer );
        Assert.True( s.App.PressActsAcrossMonitors( MouseButton.Left, toolbarStays: false ) );

        s
            .Press( 1200, 300 )
            .Move( 1260, 320 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.Same( background, s.App.State.Viewport.Frozen );
    }

    [Fact]
    public void AnExplicitFreezeOnOneMonitorFreezesOnlyItsOwn( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;

        s.Command( CommandNames.ToggleFreeze );

        Assert.False( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ).EveryMonitor );
    }

    [Fact]
    public void ATileShowsOnlyOnItsMonitorWhileThatMonitorStandsWhereItWasFrozen( )
    {
        var frozen = new FrozenBackground( Toolbar, true ) { Tiles = [Second] };

        Assert.Equal( frozen with { Asset = Second.Asset }, frozen.TileFor( "DP-2", Second.Area ) );
        Assert.Null( frozen.TileFor( "DP-2", new( 1920, 0, 3360, 900 ) ) );
        Assert.Null( frozen.TileFor( "DP-3", Second.Area ) );
    }
}
