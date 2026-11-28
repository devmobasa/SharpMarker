using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class FrozenBadgeTests
{
    private static readonly AssetId Pixels = new( new string( 'e', 64 ) );

    [Theory]
    [InlineData( true, false )]
    [InlineData( false, false )]
    [InlineData( true, true )]
    [InlineData( false, true )]
    public void ReloadHidesOnlyTheChipAndReleasesItsLayoutReservation( bool pill, bool redaction )
    {
        var config = new AppConfig { Overlay = new( ) { ShowZoomPill = pill }, Toolbar = new( ) { Visible = false } };
        var s = Frozen( config, redaction );
        s.App.Tell( new string( 'W', 200 ) );
        var before = s.App.Build( );
        var statusBefore = before.Single( node => node.Key.Owner == TestNodeNames.Status ).Bounds;
        var live = before.Single( node => node.Key.Owner == "zoom-pill:live" );
        var viewport = s.App.State.Viewport;
        var session = s.Session;
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { ShowFrozenBadge = false } } );
        var after = s.App.Build( );
        Assert.DoesNotContain( after, node => node.Key.Owner.StartsWith( "zoom-pill:frozen", StringComparison.Ordinal ) || node.Key.Owner == "zoom-pill:live" );
        Assert.Equal( viewport, s.App.State.Viewport );
        Assert.Same( session.Document, s.Session.Document );
        Assert.True( after.Single( node => node.Key.Owner == TestNodeNames.Status ).Bounds.Right > statusBefore.Right );
        Assert.Equal( pill, after.Any( node => node.Key.Owner == TestNodeNames.ZoomPill ) );
        s.App.ApplyConfiguration( config );
        Assert.Equal( live.Bounds, s.App.Build( ).Single( node => node.Key.Owner == "zoom-pill:live" ).Bounds );
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { ShowFrozenBadge = false } } );
        s.Command( CommandNames.ReturnToTransparent );
        Assert.Null( s.App.State.Viewport.Frozen );
    }

    [Theory]
    [InlineData( TestKeys.Escape )]
    [InlineData( TestKeys.CtrlShiftT )]
    public void AHiddenChipLeavesTheExistingGoLiveKeysAvailable( string key )
    {
        var s = Frozen( new( ) { Overlay = new( ) { ShowFrozenBadge = false } }, false );
        s.Key( key );
        Assert.Null( s.App.State.Viewport.Frozen );
    }

    [Fact]
    public void FocusRestoresChromeWhenOnlyTheHiddenFrozenChipWouldHaveOccupiedTheBand( )
    {
        var config = new AppConfig
        {
            Overlay = new( ) { ShowFrozenBadge = false, ShowZoomPill = false, ShowStatusBar = false, ShowFloatingBadge = false },
            Toolbar = new( ) { Visible = false }
        };
        var s = Frozen( config, false ).Command( CommandNames.ToggleFocusMode );
        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.True( s.App.State.StatusVisible );
        Assert.True( s.App.State.Toolbar.Visible );
        Assert.NotNull( s.App.State.Viewport.Frozen );
    }

    [Theory]
    [InlineData( 240, false )]
    [InlineData( 320, true )]
    [InlineData( 400, true )]
    [InlineData( 600, false )]
    public void NarrowOutputsReserveOnlyTheVisibleZoomControls( int width, bool pill )
    {
        var config = new AppConfig
        {
            Overlay = new( ) { ShowFrozenBadge = false, ShowZoomPill = pill },
            Toolbar = new( ) { Visible = false }
        };
        var s = Scenario.Start( config, size: new( width, 600 ) ).Command( CommandNames.ToggleFreeze );
        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) ).Advance( 7000 );
        var nodes = s.App.Build( );
        Assert.DoesNotContain( nodes, node => node.Key.Owner is "zoom-pill:frozen" or "zoom-pill:live" );
        var status = nodes.Single( node => node.Key.Owner == TestNodeNames.Status );
        var zoom = nodes.SingleOrDefault( node => node.Key.Owner == TestNodeNames.ZoomPill );
        if ( zoom is not null )
        {
            Assert.True( status.Bounds.Right < zoom.Bounds.Left );
        }
        else
        {
            Assert.True( status.Bounds.Right <= width );
        }

        Assert.NotNull( s.App.State.Viewport.Frozen );
    }

    [Fact]
    public void HidingTheChipDuringItsDodgeRemovesItsHitTargetAndDoesNotMoveThePill( )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false }, Overlay = new( ) { ShowStatusBar = false } };
        var s = Frozen( config, false ).Advance( 7000 );
        var chip = s.App.Build( ).Single( node => node.Key.Owner == "zoom-pill:frozen" );
        s.Press( chip.Bounds.Center.X, chip.Bounds.Top - 4 ).Advance( 160 );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "zoom-pill:frozen" && node.Offset != default );
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { ShowFrozenBadge = false } } );
        s.Release( );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( TestNodeNames.ZoomPill, StringComparison.Ordinal ) );
        Assert.NotNull( s.App.State.Viewport.Frozen );
    }

    private static Scenario Frozen( AppConfig config, bool redaction )
    {
        var s = Scenario.Start( config, size: new( 1280, 800 ) );
        if ( redaction )
        {
            s.Command( CommandNames.EnterRedactionMode ).Command( CommandNames.RedactionBlur );
            s.Press( 100, 200 ).Move( 180, 260 ).Release( );
        }
        else
        {
            s.Command( CommandNames.ToggleFreeze );
        }

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        s.Move( 300, 400 ).Advance( 9000 );

        return s;
    }
}
