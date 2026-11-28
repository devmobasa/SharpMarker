using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The zoom pill shows the zoom and drives it; a hidden toolbar says how to bring it back.</summary>
public sealed class ZoomPillTests
{
    [Fact]
    public void ThePillShowsTheZoomAndItsButtonsZoomAndReset( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        Assert.Equal( "100%", Label( s, "zoom-pill:value" ) );
        Assert.Equal( (false, true, false), (Enabled( s, "zoom-pill:out" ), Enabled( s, "zoom-pill:in" ), Enabled( s, "zoom-pill:reset" )) );
        Click( s, "zoom-pill:out" );
        Assert.Equal( 1, s.App.State.Viewport.Zoom );

        s.Command( CommandNames.ZoomIn );

        Assert.Equal( "120%", Label( s, "zoom-pill:value" ) );
        Assert.Equal( (true, true, true), (Enabled( s, "zoom-pill:out" ), Enabled( s, "zoom-pill:in" ), Enabled( s, "zoom-pill:reset" )) );
        Assert.DoesNotContain( "Zoom", Status( s ) );

        Click( s, "zoom-pill:in" );
        Assert.Equal( 1.44f, s.App.State.Viewport.Zoom, 0.01f );
        Click( s, "zoom-pill:out" );
        Assert.Equal( 1.2f, s.App.State.Viewport.Zoom, 0.01f );
        Click( s, "zoom-pill:reset" );

        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        Assert.Equal( "100%", Label( s, "zoom-pill:value" ) );
    }

    [Fact]
    public void AtTheLargestZoomZoomInIsGreyedOutAndRefused( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );
        for ( var step = 0; step < 14; step++ )
        {
            s.Command( CommandNames.ZoomIn );
        }

        Assert.Equal( Viewport.MaxZoom, s.App.State.Viewport.Zoom );
        Assert.Equal( "800%", Label( s, "zoom-pill:value" ) );
        Assert.Equal( (true, false, true), (Enabled( s, "zoom-pill:out" ), Enabled( s, "zoom-pill:in" ), Enabled( s, "zoom-pill:reset" )) );
        Assert.Equal( RefusalReason.MaxZoom, s.App.Availability( CommandNames.ZoomIn )
            .Reason );
    }

    [Theory]
    [InlineData( "hide" )]
    [InlineData( "scene" )]
    public void ThePillSurvivesHidingTheOverlayAndChangingScene( string how )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );

        if ( how == "hide" )
        {
            s.Effects.AddRange( s.App.Suspend( )
                .Effects );
        }
        else
        {
            s.Command( CommandNames.NewScene );
        }

        Assert.Equal( "100%", Label( s, "zoom-pill:value" ) );
    }

    [Fact]
    public void At100PercentThePillHidesWithTheStatusLineButStaysWhileZoomed( )
    {
        var s = Scenario.Start( size: new( 1280, 800 ) );

        s.Command( CommandNames.ToggleStatusBar );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( TestNodeNames.ZoomPill, StringComparison.Ordinal ) );

        s.Command( CommandNames.ZoomIn );

        Assert.Equal( "120%", Label( s, "zoom-pill:value" ) );
    }

    [Fact]
    public void TheStatusLineEndsBeforeThePill( )
    {
        var s = Scenario.Start( size: new( 400, 600 ) );

        var nodes = s.App.Build( );

        var status = nodes.Single( node => node.Key.Owner == TestNodeNames.Status ).Bounds;

        Assert.True( status.Right <=
                     nodes.Single( node => node.Key.Owner == TestNodeNames.ZoomPill )
                         .Bounds.Left -
                     8, $"The status ends at {status.Right}" );
    }

    [Fact]
    public void OnABandTooNarrowForThePillAndTheStatusThePillShowsOnlyWhileZoomed( )
    {
        var s = Scenario.Start( size: new( 300, 600 ) );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( TestNodeNames.ZoomPill, StringComparison.Ordinal ) );

        s.Command( CommandNames.ZoomIn );

        Assert.Equal( "120%", Label( s, "zoom-pill:value" ) );
    }

    [Fact]
    public void AHiddenToolbarIsNamedInTheStatusWithTheKeyThatRestoresIt( )
    {
        var s = Scenario.Start( );
        Assert.DoesNotContain( "Toolbar hidden", Status( s ) );

        s.Command( CommandNames.ToggleToolbar );

        Assert.Contains( "Toolbar hidden · Shift+F8", Status( s ) );

        s.Key( TestKeys.ShiftF8 );

        Assert.DoesNotContain( "Toolbar hidden", Status( s ) );
    }

    private static string Status( Scenario s ) => (( StatusVisual ) s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.Status )
        .Payload).Text;

    private static string Label( Scenario s, string owner ) =>
        Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == owner )
                .Payload ).Label;

    private static bool Enabled( Scenario s, string owner ) =>
        Assert.IsType<WidgetVisual>( s
                .App.Build( )
                .Single( node => node.Key.Owner == owner )
                .Payload ).Enabled;

    private static void Click( Scenario s, string owner )
    {
        var center = s
            .App.Build( )
            .Single( node => node.Key.Owner == owner ).Bounds.Center;

        s
            .Press( center.X, center.Y )
            .Release( );
    }
}
