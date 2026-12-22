using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PageMotionTests
{
    [Theory]
    [InlineData( CommandNames.TogglePresenterMode )]
    [InlineData( CommandNames.ToggleFocusMode )]
    [InlineData( CommandNames.TogglePassthrough )]
    public void ChromeHidingModesRemoveAClosingPanelSnapshotImmediately( string mode )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ) ).Command( CommandNames.ToggleSceneList ).Advance( 150 );
        s.App.PassthroughSupported = true;
        _ = s.App.Build( );
        s.Key( TestKeys.Escape );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "boards:panel" );

        s.Command( mode );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "boards:panel" );
        s.Command( mode );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "boards:panel" );
    }

    [Fact]
    public void ChoosingAPageCardStartsItsSnapshotAtThatCardAndCommitsBeforeTheFirstFrame( )
    {
        var s = PaperPages( ).Command( CommandNames.ToggleSceneList ).Advance( 150 );
        var page = s.Session.Document.PagesOf( BoardId.Whiteboard ).First( );
        var card = s.App.Build( ).Single( node => node.Key.Owner == TestNodeNames.BoardsCard && node.Key.Local == 0 ).Bounds;
        s.Press( card.Center.X, card.Center.Y ).Release( );

        Assert.Equal( page.Id, s.Scene.Id );
        Assert.Equal( card, Transition( s ).Card );
        Assert.Equal( 0, Transition( s ).Progress );
        s.Advance( 144 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PageTransitionVisual );
    }

    [Fact]
    public void ThePanelGrowsFromTheBadgeOrThePeekStripThatOpenedIt( )
    {
        var config = Scenario.StillToolbar( new( ) { Overlay = new( ) { FloatingBadgeAlways = true } } );
        var badge = Scenario.Start( config );
        var badgeNode = badge.App.Build( ).Single( node => node.Key.Owner == "board-badge" );
        badge.Command( CommandNames.ToggleSceneList );
        AssertOrigin( badgeNode.Bounds.Center, Panel( badge ) );

        var peek = Scenario.Start( Scenario.StillToolbar( ) ).Command( CommandNames.PeekBoards ).Advance( 180 );
        var strip = peek.App.Build( ).Single( node => node.Key.Owner == "peek:strip" );
        peek.Command( CommandNames.ToggleSceneList );
        AssertOrigin( strip.Bounds.Center, Panel( peek ) );
    }

    private static void AssertOrigin( Point2 expected, DisplayNode panel )
    {
        Assert.Equal( expected.X, panel.Offset.X / (1 - panel.CoordinateScale), precision: 3 );
        Assert.Equal( expected.Y, panel.Offset.Y / (1 - panel.CoordinateScale), precision: 3 );
    }

    [Fact]
    public void SamplingCanSettleEveryVisualTransitionWithoutChangingItsCommittedDocument( )
    {
        var s = PaperPages( ).Command( CommandNames.PreviousScene );
        var document = s.Session.Document;
        Assert.True( s.App.IsTransitioning );
        s.App.SettleVisualTransitions( );
        Assert.False( s.App.IsTransitioning );
        Assert.Same( document, s.Session.Document );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PageTransitionVisual );

        s.Command( CommandNames.ToggleSceneList );
        Assert.True( s.App.IsTransitioning );
        s.App.SettleVisualTransitions( );
        Assert.False( s.App.IsTransitioning );
        Assert.Equal( 1, Panel( s ).CoordinateScale );
        s.Key( TestKeys.Escape );
        Assert.True( s.App.IsTransitioning );
        s.App.SettleVisualTransitions( );
        Assert.False( s.App.IsTransitioning );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "boards:panel" );

        s.Command( CommandNames.ToolbarLayoutSimple );
        Assert.True( s.App.IsTransitioning );
        s.App.SettleVisualTransitions( );
        Assert.False( s.App.IsTransitioning );
    }

    [Fact]
    public void ToolbarLayoutMotionEndsAtOneHundredFiftyMillisecondsAndKeepsCommandsUsable( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: new( 1920, 1080 ) );
        _ = s.App.Build( );
        s.Command( CommandNames.ToolbarLayoutSimple );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner.EndsWith( ":leaving", StringComparison.Ordinal ) );
        s.Command( CommandNames.EnterEllipseMode );
        Assert.Equal( Tool.Ellipse, s.Session.Tools.CurrentTool );
        s.Advance( 149 );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner.EndsWith( ":leaving", StringComparison.Ordinal ) );
        s.Advance( 1 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.EndsWith( ":leaving", StringComparison.Ordinal ) );

        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.On } } );
        s.Command( CommandNames.ToolbarLayoutAdvanced );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.EndsWith( ":leaving", StringComparison.Ordinal ) );
    }

    /// <summary>
    /// During the slide, the Pen is drawn where the grip will be; a press there settles the slide and neither moves the toolbar nor acts.
    /// </summary>
    [Fact]
    public void APressDuringTheToolbarLayoutSlideOnlySettlesIt( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: new( 1920, 1080 ) );
        _ = s.App.Build( );
        s.Command( CommandNames.ToolbarLayoutSimple );
        var toolbar = s.App.State.Toolbar;
        var tool = s.Session.Tools.CurrentTool;

        s
            .Press( 576, 29 )
            .Move( 700, 200 )
            .Release( );

        Assert.False( s.App.IsTransitioning );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.EndsWith( ":leaving", StringComparison.Ordinal ) );
        Assert.Equal( toolbar, s.App.State.Toolbar );
        Assert.Equal( tool, s.Session.Tools.CurrentTool );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void PageOrderSlidesCommitImmediatelyAndEndOnTheModelClock( )
    {
        var s = PaperPages( );
        var second = s.Scene.Id;
        s.Command( CommandNames.PreviousScene );
        var first = s.Scene.Id;
        Assert.NotEqual( second, first );
        var previous = Transition( s );
        Assert.Equal( second, previous.Previous.Id );
        Assert.Equal( first, previous.Next.Id );
        Assert.Equal( -1, previous.Direction );
        Assert.False( previous.FadeOnly );
        Assert.Equal( 0, previous.Progress );

        s.Advance( 72 );
        Assert.InRange( Transition( s ).Progress, 0.5f, 1 );
        s.Advance( 72 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PageTransitionVisual );
        s.Command( CommandNames.NextScene );
        Assert.Equal( 1, Transition( s ).Direction );
        s
            .Advance( 144 )
            .Advance( 5000 );
        Assert.Null( s.App.NextDelay( ) );
    }

    /// <summary>
    /// The first frame of a switch paints the page opened. However long that takes, the motion runs its whole length from the moment the frame
    /// is on screen, and frames shown later do not hold it back again.
    /// </summary>
    [Theory]
    [InlineData( 0 )]
    [InlineData( 90 )]
    [InlineData( 400 )]
    public void ASwitchMovesForItsWholeTimeFromItsFirstShownFrame( int paintMilliseconds )
    {
        var s = PaperPages( ).Command( CommandNames.PreviousScene );
        Assert.Equal( 0, Transition( s ).Progress );
        s.Wait( paintMilliseconds );
        s.App.FrameShown( );

        Assert.Equal( 0, Transition( s ).Progress );
        Assert.Equal( 16, s.App.NextDelay( )!.Value.TotalMilliseconds, precision: 1 );
        s.Advance( 143 );
        Assert.InRange( Transition( s ).Progress, 0.9f, 1 );
        s.App.FrameShown( );
        s.Advance( 1 );
        s.App.FrameShown( );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PageTransitionVisual );
    }

    [Fact]
    public void LiveDesktopAndBoardChangesFadeAndReducedMotionIsInstantEvenOnReload( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ) );
        s.Command( CommandNames.SwitchBoard, BoardId.Whiteboard );
        Assert.True( Transition( s ).FadeOnly );
        s.Advance( 119 );
        Assert.Contains( s.App.Build( ), node => node.Payload is PageTransitionVisual );
        s.Advance( 1 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PageTransitionVisual );

        s.Command( CommandNames.SwitchBoard, BoardId.Overlay );
        var config = s.App.State.Config;
        s.App.ApplyConfiguration( config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.On } } );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PageTransitionVisual );
        s.App.ApplyConfiguration( config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.Off } } );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PageTransitionVisual );
        s.App.ApplyConfiguration( config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.On } } );
        s.Command( CommandNames.SwitchBoard, BoardId.Whiteboard );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PageTransitionVisual );
    }

    [Fact]
    public void InputDuringMotionDrawsOnlyOnTheNewPageAndExportUsesThatCommittedSnapshot( )
    {
        var s = PaperPages( );
        var old = s.Scene.Id;
        s.Command( CommandNames.PreviousScene );
        Assert.Contains( s.App.Build( ), node => node.Payload is PageTransitionVisual );
        s
            .Press( 200, 220 )
            .Move( 250, 250 )
            .Release( );
        Assert.Single( s.Scene.Shapes );
        Assert.Empty( s.Session.Document.Scenes.Single( page => page.Id == old ).Shapes );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PageTransitionVisual );
        s.Command( CommandNames.CopyCanvasPng );
        var export = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        Assert.Equal( s.Scene.Id, export.Scene );
        Assert.Single( export.Snapshot.Document.Active.Shapes );
    }

    [Fact]
    public void PanelOpeningAndClosingAreBoundedAndClosingReleasesItsInputImmediately( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Command( CommandNames.ToggleSceneList );
        var initial = Panel( s );
        Assert.InRange( initial.CoordinateScale, 0.001f, 0.1f );
        s.Advance( 75 );
        Assert.InRange( Panel( s ).CoordinateScale, initial.CoordinateScale, 1 );
        s.Advance( 75 );
        Assert.Equal( 1, Panel( s ).CoordinateScale );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Boards, s.Surfaces );
        s
            .Advance( 150 )
            .Advance( 5000 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "boards:panel" );
        Assert.Null( s.App.NextDelay( ) );
    }

    private static Scenario PaperPages( ) => Scenario
        .Start( Scenario.StillToolbar( ) )
        .Command( CommandNames.SwitchBoard, BoardId.Whiteboard )
        .Advance( 120 )
        .Command( CommandNames.NewScene );

    private static PageTransitionVisual Transition( Scenario s ) => Assert.IsType<PageTransitionVisual>(
        Assert.Single( s.App.Build( ), node => node.Payload is PageTransitionVisual ).Payload );

    private static DisplayNode Panel( Scenario s ) => Assert.Single( s.App.Build( ), node => node.Key.Owner == "boards:panel" );
}
