using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The controller's side of one canvas across several monitors: surface offsets, passthrough per monitor, and when chrome may move.</summary>
public sealed class SeveralMonitorsTests
{
    [Fact]
    public void TheSurfaceOffsetShowsEachMonitorItsOwnPartOfTheCanvas( )
    {
        var second = new Viewport( new( 640, 540 ) ) { SurfaceOffset = new( 1000, 0 ) };

        Assert.Equal( new Point2( 100, 300 ), second.ToScreen( new Point2( 1100, 300 ) ) );
        Assert.Equal( new Point2( 1100, 300 ), second.ToScene( new Point2( 100, 300 ) ) );
        Assert.Equal( new Vector2( 1000, 0 ), second.Reset( ).SurfaceOffset );

        var moved = second with { Offset = new( 50, 20 ) };
        Assert.Equal( new Point2( 50, 280 ), moved.ToScreen( new Point2( 1100, 300 ) ) );
    }

    [Fact]
    public void AResizeKeepsTheSurfaceOffsetUnlessTheToolbarMovesToAnotherMonitor( )
    {
        var s = Scenario.Start( );

        s.App.ResizeViewport( new( 640, 540 ), new Vector2( 1000, 0 ) );
        Assert.Equal( new Vector2( 1000, 0 ), s.App.State.Viewport.SurfaceOffset );
        Assert.Equal( new Size2( 640, 540 ), s.App.State.Viewport.Size );

        s.App.ResizeViewport( new( 800, 540 ) );
        Assert.Equal( new Vector2( 1000, 0 ), s.App.State.Viewport.SurfaceOffset );
    }

    [Theory]
    [InlineData( CommandNames.ZoomIn )]
    [InlineData( CommandNames.ToggleFreeze )]
    public void ZoomAndFreezeWorkAcrossMonitorsOnTheToolbarsMonitor( string name )
    {
        var s = Scenario.Start( );
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );

        Assert.True( s.App.Availability( name ).Available );
    }

    [Fact]
    public void AZoomKeepsTheToolbarOnItsMonitorUntilItEnds( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );

        s.Move( 300, 300 ).Scroll( 3, Modifiers.Ctrl | Modifiers.Alt );

        Assert.True( s.App.State.Viewport.Zoom > 1 );
        Assert.False( s.App.CanFollowPointer );
        Assert.False( s.App.PressActsAcrossMonitors( MouseButton.Left, toolbarStays: false ) );
    }

    [Fact]
    public void AStrokeCarriedPastTheSurfaceEdgeOntoAnotherMonitorIsOneStroke( )
    {
        var s = Scenario.Start( size: new( 960, 540 ) );
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );

        s
            .Press( 800, 300 )
            .Move( 980, 300 )
            .Move( 1320, 300 )
            .Release( );

        var stroke = Assert.Single( s.Scene.Shapes );
        Assert.True( s.App.State.Kinds.WorldBounds( stroke, s.App.State.ShapeContext ).Right > 1300 );
        Assert.Single( s.App.State.Session.Histories[s.Scene.Id].Undo );
    }

    [Fact]
    public void TheToolbarMayFollowThePointerOnlyWhenNothingIsUnderWay( )
    {
        var s = Scenario.Start( );
        Assert.True( s.App.CanFollowPointer );

        s.Press( 300, 300 ).Move( 340, 310 );
        Assert.False( s.App.CanFollowPointer );

        s.Release( );
        Assert.True( s.App.CanFollowPointer );

        s.Key( "Ctrl+K" );
        Assert.False( s.App.CanFollowPointer );
    }

    /// <summary>
    /// A freeform polygon draft stays open after its first click is released, so the toolbar does not follow the pointer to another monitor
    /// and cancel it, while a left press on another monitor showing the active page can still place the next vertex.
    /// </summary>
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AnUnfinishedFreeformPolygonKeepsTheToolbarFromFollowingUntilItEnds( bool finish )
    {
        var s = Scenario.Start( );
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );

        s
            .Command( CommandNames.EnterFreeformPolygonMode )
            .Press( 300, 300 )
            .Release( )
            .Advance( 500 )
            .Press( 450, 300 )
            .Release( )
            .Advance( 500 )
            .Press( 375, 420 )
            .Release( );

        Assert.False( s.App.CanFollowPointer );
        Assert.True( s.App.PressActsAcrossMonitors( MouseButton.Left, toolbarStays: false ) );

        s.Key( finish ? TestKeys.Enter : TestKeys.Escape );

        Assert.True( s.App.CanFollowPointer );
        Assert.Equal( finish ? 1 : 0, s.Scene.Shapes.Length );
    }

    [Fact]
    public void BlurOnTheLiveDesktopFreezesEveryMonitorFirst( )
    {
        var initial = Session.Create( );
        initial = initial with { Tools = initial.Tools with { CurrentTool = Tool.Redaction, Redaction = new( RedactionMode.Blur ) } };
        var s = Scenario.Start( session: initial );
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );

        s
            .Press( 200, 200 )
            .Move( 320, 280 )
            .Release( );

        var capture = Assert.Single( s.Effects.OfType<CaptureBackground>( ) );
        Assert.True( capture.Redaction );
        Assert.True( capture.EveryMonitor );
        Assert.Empty( s.Scene.Shapes );
    }

    [Theory]
    [InlineData( Tool.Pen, MouseButton.Left, true )]
    [InlineData( Tool.Rectangle, MouseButton.Left, true )]
    [InlineData( Tool.Pen, MouseButton.Right, false )]
    [InlineData( Tool.Text, MouseButton.Left, false )]
    [InlineData( Tool.Select, MouseButton.Left, false )]
    public void OnlyStrokesAndShapesActAtOnceOnAnotherMonitor( Tool tool, MouseButton button, bool acts )
    {
        var initial = Session.Create( );
        var s = Scenario.Start( session: initial with { Tools = initial.Tools with { CurrentTool = tool } } );

        Assert.Equal( acts, s.App.PressActsAcrossMonitors( button, toolbarStays: false ) );
    }

    [Fact]
    public void TheToolbarTakesTheMonitorsOwnPassthroughWhereItArrives( )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );

        s.App.TakeMonitorPassthrough( true );
        Assert.True( s.App.Passthrough );
        Assert.False( s.App.PressActsAcrossMonitors( MouseButton.Left, toolbarStays: false ) );

        s.App.TakeMonitorPassthrough( false );
        Assert.False( s.App.Passthrough );
        Assert.True( s.App.PressActsAcrossMonitors( MouseButton.Left, toolbarStays: false ) );
    }

    [Fact]
    public void WhereTheToolbarStaysAStrokeOnAnotherMonitorDrawsWhileItsMonitorKeepsPassingInputThrough( )
    {
        var s = Scenario.Start( size: new( 960, 540 ) );
        s.App.PassthroughSupported = true;
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );
        s.App.TakeMonitorPassthrough( true );
        Assert.True( s.App.PressActsAcrossMonitors( MouseButton.Left, toolbarStays: true ) );

        // A press on the toolbar's own monitor, away from the chip, still reaches the desktop.
        s
            .Press( 300, 300 )
            .Move( 360, 320 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );

        s
            .Press( 1200, 300 )
            .Move( 1260, 320 );

        Assert.True( s.App.PassingThrough );
        Assert.False( s.App.DrawingKeyboard );
        Assert.NotNull( s.App.InputArea );

        s
            .Move( 1320, 340 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.True( s.App.Passthrough );
        Assert.True( s.App.PassingThrough );
    }

    /// <summary>
    /// The toolbar arrives at a monitor that already shows a page of its own, which becomes the active one: no page transition plays over
    /// what is already on screen, as one would for a switch in the boards panel.
    /// </summary>
    [Fact]
    public void ShowingTheToolbarMonitorsOwnPagePlaysNoTransition( )
    {
        var initial = Session.Create( );
        var other = Scene.Create( "Kept" );
        var session = initial with
        {
            Document = initial.Document with { Scenes = initial.Document.Scenes.Add( other ) },
            Histories = initial.Histories.SetItem( other.Id, SceneHistory.Empty )
        };

        var s = Scenario.Start( session: session );
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );

        s.App.ShowPage( other.Id );

        Assert.Equal( other.Id, s.Scene.Id );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is PageTransitionVisual );
    }

    /// <summary>
    /// A freeform polygon is finished and cancelled with keys: beside a monitor in passthrough it draws while drawing has the keyboard, and
    /// waits for the toolbar once input passes through again.
    /// </summary>
    [Fact]
    public void BesideAMonitorPassingInputThroughAPolygonWaitsForTheToolbar( )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );
        s.App.TakeMonitorPassthrough( true );

        // Drawing takes the keyboard back for a while, long enough to choose the freeform polygon, then input passes through again.
        s.Command( CommandNames.PassthroughDrawToggle );
        s.Command( CommandNames.EnterFreeformPolygonMode );
        Assert.True( s.App.PressActsAcrossMonitors( MouseButton.Left, toolbarStays: true ) );

        s.Command( CommandNames.PassthroughDrawToggle );

        Assert.True( s.App.PassingThrough );
        Assert.False( s.App.PressActsAcrossMonitors( MouseButton.Left, toolbarStays: true ) );
    }

    [Fact]
    public void AScreenshotOfAllMonitorsAsksForEveryMonitorAsOnePicture( )
    {
        var s = Scenario.Start( );
        s.App.DirectCapture = true;
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );

        s.Command( CommandNames.CaptureAllMonitors );

        Assert.Equal( "monitors", Assert.Single( s.Effects.OfType<CaptureScreen>( ) ).Area );
    }

    /// <summary>
    /// A paste still reading the clipboard belongs to the monitor it was asked on, where its objects are placed, so the toolbar stays there
    /// until it completes, however it would move.
    /// </summary>
    [Fact]
    public void APasteOnItsWayHoldsTheToolbarsMonitor( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );
        Assert.False( s.App.HoldsItsMonitor );

        s.Command( CommandNames.PasteShapes );

        Assert.True( s.App.State.Operations.IsBusy( OperationSlot.ShapeClipboard ) );
        Assert.True( s.App.HoldsItsMonitor );
    }

    /// <summary>
    /// A paste asked for under the pointer on one monitor lands there, in that monitor's view, even when the toolbar had to move to another
    /// monitor before it arrived, as when its monitor was unplugged.
    /// </summary>
    [Fact]
    public void APasteLandsWhereItWasAskedForAfterTheToolbarHadToLeaveThatMonitor( )
    {
        var s = Scenario.Start( );
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );
        s.App.ResizeViewport( new( 640, 540 ), new Vector2( 1000, 0 ) );
        s.Move( 300, 300 ).Command( CommandNames.PasteShapes );

        var paste = Assert.Single( s.Effects.OfType<ReadPaste>( ) );
        var shape = new RectangleShape
        {
            Id = ShapeId.New( ),
            Placement = default,
            Size = new( 100, 50 ),
            Style = s.Session.Tools.StyleFor( Tool.Rectangle )
        };

        s.App.ResizeViewport( new( 800, 540 ), default( Vector2 ) );
        s.Complete( paste, new PastedShapes( s.Scene.Id, [shape], [], "shapes" ) );

        Assert.Equal( new Point2( 1250, 275 ), Assert.Single( s.Scene.Shapes ).Placement.Origin );
    }

    [Theory]
    [InlineData( CommandNames.ToggleWhiteboard, ChromeMode.None )]
    [InlineData( CommandNames.TogglePresenterMode, ChromeMode.Presenter )]
    public void AMonitorLeftInPassthroughTakesDrawingWhereItShowsABoardOrPresents( string command, ChromeMode mode )
    {
        var s = Scenario.Start( );
        s.App.PassthroughSupported = true;
        s.App.ConfigureOutputs( "DP-1", 2, views: 2 );
        s.Command( command );

        s.App.TakeMonitorPassthrough( true );

        Assert.False( s.App.Passthrough );
        Assert.Equal( mode, s.App.State.ChromeMode );
    }
}
