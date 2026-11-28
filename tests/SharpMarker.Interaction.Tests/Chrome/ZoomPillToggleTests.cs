using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Wayscriber's zoom chip toggle: the pill hides, and the zoom moves to the status line or the corner badge.</summary>
public sealed class ZoomPillToggleTests
{
    private static readonly AssetId Pixels = new( new string( 'c', 64 ) );

    [Fact]
    public void TheToggleHidesThePillAndTheStatusLineShowsTheZoomInstead( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ZoomIn );

        Assert.NotNull( Pill( s ) );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleZoomChip ) );
        Assert.DoesNotContain( Segments( s ), IsReadout );

        s.Command( CommandNames.ToggleZoomChip );

        Assert.Null( Pill( s ) );
        Assert.False( s.App.Widgets.IsChecked( CommandNames.ToggleZoomChip ) );
        Assert.Equal( "Zoom pill off", s.App.State.Notices.Text );
        Assert.Contains( Readout( s ), Segments( s ) );
        Assert.Empty( s.Effects.OfType<SaveConfiguration>( ) );

        s.Command( CommandNames.ToggleZoomLock );

        Assert.Contains( Readout( s ) + " locked", Segments( s ) );

        s
            .Command( CommandNames.ToggleZoomLock )
            .Command( CommandNames.ResetZoom );

        Assert.DoesNotContain( Segments( s ), IsReadout );

        s.Command( CommandNames.ToggleZoomChip );

        Assert.NotNull( Pill( s ) );
        Assert.Equal( "Zoom pill on", s.App.State.Notices.Text );
    }

    [Fact]
    public void WithoutTheStatusLineTheCornerBadgeShowsTheZoomBesideTheBoardOrAlone( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.ToggleZoomChip )
            .Command( CommandNames.ToggleStatusBar );

        Assert.Equal( $"{Readout( s )} | Board 1/3: Transparent | Page 1/1", BadgeLabel( s ) );

        s.Command( CommandNames.ToggleFloatingBadge );

        Assert.Equal( Readout( s ), BadgeLabel( s ) );

        s.Command( CommandNames.ResetZoom );

        Assert.Null( Badge( s ) );

        s
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.ToggleZoomChip );

        Assert.Null( Badge( s ) );
        Assert.NotNull( Pill( s ) );
    }

    [Fact]
    public void ANoticeWithTheStatusBarOffLeavesTheZoomToTheCornerBadgeAlone( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.ToggleStatusBar )
            .Command( CommandNames.ToggleZoomChip );

        Assert.Equal( "Zoom pill off", s.App.State.Notices.Text );
        Assert.DoesNotContain( Segments( s ), IsReadout );
        Assert.StartsWith( Readout( s ), BadgeLabel( s ), StringComparison.Ordinal );
    }

    [Fact]
    public void ANarrowStatusLineLeadsWithTheZoomSoItIsNeverLeftOut( )
    {
        var narrow = Zoomed( new( 280, 600 ) );
        var wide = Zoomed( new( 1280, 600 ) );

        var first = Parts( narrow )[0];
        Assert.Equal( Readout( narrow ), first.Segment.Label );
        Assert.Equal( Parts( wide )[0].Width, first.Width );
        Assert.True( Parts( narrow ).Length < Parts( wide ).Length );

        static Scenario Zoomed( Size2 size ) => Scenario
            .Start( size: size )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.ToggleZoomChip )
            .Advance( 10_000 );
    }

    [Fact]
    public void ANarrowCornerBadgeLeadsWithTheZoomSoCuttingItShortKeepsIt( )
    {
        var s = Scenario
            .Start( size: new( 240, 600 ) )
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.ToggleZoomChip )
            .Command( CommandNames.ToggleStatusBar );

        Assert.StartsWith( Readout( s ) + " | Board 1/3", BadgeLabel( s ), StringComparison.Ordinal );
    }

    [Theory]
    [InlineData( CommandNames.TogglePresenterMode )]
    [InlineData( CommandNames.ToggleFocusMode )]
    public void ChromeModesHideTheMovedZoomAndFocusCountsItAsChrome( string mode )
    {
        var config = new AppConfig { Toolbar = new( ) { Visible = false }, Overlay = new( ) { ShowStatusBar = false, ShowFloatingBadge = false } };
        var s = Scenario
            .Start( config )
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.ToggleZoomChip );

        Assert.Equal( Readout( s ), BadgeLabel( s ) );

        s.Command( mode );

        Assert.NotEqual( ChromeMode.None, s.App.State.ChromeMode );
        Assert.Null( Badge( s ) );
        Assert.Null( Pill( s ) );
    }

    [Fact]
    public void AHiddenPillLeavesTheFrozenChipInItsPlaceAndGoLiveStillWorks( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 100, 200 )
            .Move( 180, 260 )
            .Release( );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );
        var pill = Pill( s )!.Bounds;

        s.Command( CommandNames.ToggleZoomChip );

        Assert.Null( Pill( s ) );
        Assert.Equal( pill.Right, Node( s, "zoom-pill:frozen" )!.Bounds.Right );

        var live = Node( s, "zoom-pill:live" )!.Bounds.Center;
        s
            .Press( live.X, live.Y )
            .Release( );

        Assert.Null( s.App.State.Viewport.Frozen );
        Assert.Null( Node( s, "zoom-pill:frozen" ) );
    }

    [Fact]
    public void TheSettingDecidesHowTheOverlayStartsAndOnlyItsOwnChangeOverridesTheToggle( )
    {
        var config = new AppConfig { Overlay = new( ) { ShowZoomPill = false } };
        var s = Scenario.Start( config );

        Assert.Null( Pill( s ) );

        s.Command( CommandNames.ToggleZoomChip );

        Assert.NotNull( Pill( s ) );

        s.App.ApplyConfiguration( config with { Drawing = config.Drawing with { DefaultThickness = 12 } } );

        Assert.NotNull( Pill( s ) );

        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { ShowZoomPill = true } } );
        s.App.ApplyConfiguration( config );

        Assert.Null( Pill( s ) );
    }

    private static string Readout( Scenario s ) => FormattableString.Invariant( $"Zoom {MathF.Round( s.App.State.Viewport.Zoom * 100 )}%" );

    private static bool IsReadout( string label ) => label.StartsWith( "Zoom ", StringComparison.Ordinal ) && label.Contains( '%' );

    private static DisplayNode? Node( Scenario s, string owner ) => s
        .App.Build( )
        .SingleOrDefault( node => node.Key.Owner == owner );

    private static DisplayNode? Pill( Scenario s ) => Node( s, TestNodeNames.ZoomPill );

    private static DisplayNode? Badge( Scenario s ) => Node( s, "board-badge" );

    private static string BadgeLabel( Scenario s ) => Assert.IsType<ChipVisual>( Badge( s )!.Payload ).Label;

    /// <summary>The labels the status bar laid out, after it left out what did not fit.</summary>
    private static string[] Segments( Scenario s ) => [.. Parts( s ).Select( part => part.Segment.Label )];

    private static StatusPart[] Parts( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<StatusVisual>( )
            .Single( )
            .Parts
    ];
}
