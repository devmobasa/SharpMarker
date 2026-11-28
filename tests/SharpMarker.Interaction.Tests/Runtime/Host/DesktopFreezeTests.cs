using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A freeze lives in memory for one showing: a blur keeps it through the zoom, and Go live, hiding or losing the blur ends it.</summary>
public sealed class DesktopFreezeTests
{
    private static readonly AssetId Pixels = new( new string( 'c', 64 ) );

    [Fact]
    public void ABlurKeepsItsFreezeThroughTheZoomAndTheZoomMagnifiesTheSamePixels( )
    {
        var s = Blurred( );
        s.Command( CommandNames.ZoomIn );
        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );

        s.Effects.Clear( );
        s.Command( CommandNames.ResetZoom );

        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );
        Assert.Empty( s.Effects.OfType<ClearFrozenAsset>( ) );
    }

    [Fact]
    public void WithoutABlurTheZoomsFreezeEndsAtOneHundredPercent( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.ZoomIn );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        Assert.NotNull( s.App.State.Viewport.Frozen );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "zoom-pill:live" );

        s.Command( CommandNames.ResetZoom );

        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Contains( s.Effects, effect => effect is ClearFrozenAsset );
    }

    [Fact]
    public void ASecondBlurReusesTheFreeze( )
    {
        var s = Blurred( )
            .Press( 400, 200 )
            .Move( 480, 260 )
            .Release( );

        Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.Equal( 2, s.Scene.Shapes.Length );
    }

    [Theory]
    [InlineData( "chip" )]
    [InlineData( "key" )]
    [InlineData( "escape" )]
    public void GoLiveEndsTheFreezeAndKeepsTheBlur( string how )
    {
        var s = Blurred( );
        var blur = Assert.Single( s.Scene.Shapes );
        Assert.Equal( "Frozen", Label( s, "zoom-pill:frozen-label" ) );
        Assert.Equal( "Go live", Label( s, "zoom-pill:live" ) );
        s.Effects.Clear( );

        switch ( how )
        {
            case "chip":
                var button = s
                    .App.Build( )
                    .Single( node => node.Key.Owner == "zoom-pill:live" ).Bounds.Center;

                s
                    .Press( button.X, button.Y )
                    .Release( );

                break;
            case "key":
                s.Key( TestKeys.CtrlShiftT );

                break;
            default:
                s.Key( TestKeys.Escape );

                break;
        }

        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Contains( s.Effects, effect => effect is ClearFrozenAsset );
        Assert.Equal( "Back to the live screen · blurs wait for the next freeze", s.App.State.Notices.Text );
        Assert.Equal( blur, Assert.Single( s.Scene.Shapes ) );
        Assert.IsType<InheritBackground>( s.Scene.Background );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "zoom-pill:live" );
    }

    [Fact]
    public void HidingTheOverlayEndsTheFreeze( )
    {
        var s = Blurred( );

        s.Effects.AddRange( s.App.Suspend( )
            .Effects );

        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Contains( s.Effects, effect => effect is ClearFrozenAsset );
    }

    [Fact]
    public void DeletingTheLastBlurReturnsToTheLiveDesktop( )
    {
        var s = Blurred( )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects )
            .Command( CommandNames.DeleteSelected );

        Assert.Empty( s.Scene.Shapes );
        Assert.Null( s.App.State.Viewport.Frozen );
    }

    [Fact]
    public void TheStatusLineEndsBeforeTheFrozenChip( )
    {
        var s = Blurred( 800 );

        var nodes = s.App.Build( );

        Assert.StartsWith( "Desktop frozen for the blur", s.App.State.Notices.Text, StringComparison.Ordinal );
        var status = nodes.Single( node => node.Key.Owner == TestNodeNames.Status ).Bounds;

        Assert.True( status.Right <=
                     nodes.Single( node => node.Key.Owner == "zoom-pill:frozen" )
                         .Bounds.Left -
                     8, $"The status ends at {status.Right}" );
    }

    [Fact]
    public void ABandTooNarrowForTheChipLeavesItOutAndTheKeyStillGoesLive( )
    {
        var s = Blurred( 300 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner is "zoom-pill:frozen" or "zoom-pill:live" );
        Assert.Equal( "100%", Label( s, "zoom-pill:value" ) );

        s.Key( TestKeys.CtrlShiftT );

        Assert.Null( s.App.State.Viewport.Frozen );
    }

    private static Scenario Blurred( float width = 1280 )
    {
        var s = Scenario
            .Start( size: new( width, 800 ) )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 100, 200 )
            .Move( 180, 260 )
            .Release( );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        Assert.Equal( Pixels, s.App.State.Viewport.Frozen?.Asset );

        return s;
    }

    private static string Label( Scenario s, string owner ) =>
        Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == owner )
                .Payload ).Label;
}
