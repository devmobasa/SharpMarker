using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Presenter mode's locked Laser on every path that could change the tool, the presentation mode or the drawing without a command's
/// availability: the default mouse buttons, a near eraser end, a held eraser, a command's side effect and an opened session; and the
/// temporary choices it reconciles when the configuration reloads while presenting.
/// </summary>
public sealed class PresenterLockTests
{
    private const string LockRefusal = "Presenter mode keeps the Laser; leave it to choose another tool";

    [Fact]
    public void AMiddlePressOnlyRingsAndOpensNoRadialMenu( )
    {
        var s = Locked( )
            .Press( 300, 300, button: MouseButton.Middle );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
        Assert.Single( Pulses( s ) );

        s.Release( button: MouseButton.Middle );

        Assert.DoesNotContain( TestSurfaceNames.RadialMenu, s.Surfaces );
    }

    [Fact]
    public void ARightClickOnAShapeOnlyRingsAndNeitherSelectsItNorOpensTheMenu( )
    {
        var s = Scenario
            .Start( Lock( ) )
            .Press( 300, 200 )
            .Move( 360, 240 )
            .Release( )
            .Command( CommandNames.TogglePresenterMode )
            .Press( 330, 220, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Empty( s.App.State.Selection );
        Assert.DoesNotContain( TestSurfaceNames.Menu, s.Surfaces );
        Assert.Single( Pulses( s ) );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
    }

    [Fact]
    public void AMiddleDragMappedToAToolOnlyRingsWhileZoomedAndAnUnmappedOnePans( )
    {
        var mapped = Lock( ) with { Drawing = new( ) { DragTools = new( ) { Middle = new( ) { DragTool = DragTool.Rectangle } } } };
        var s = Zoomed( Scenario.Start( mapped ) )
            .Press( 300, 300, button: MouseButton.Middle )
            .Move( 380, 360 )
            .Release( button: MouseButton.Middle );

        Assert.Empty( s.Scene.Shapes );
        Assert.Single( Pulses( s ) );

        var panned = Zoomed( Scenario.Start( Lock( ) ) );
        var before = panned.App.State.Viewport;
        panned
            .Press( 300, 300, button: MouseButton.Middle )
            .Move( 380, 360 )
            .Release( button: MouseButton.Middle );

        Assert.NotEqual( before, panned.App.State.Viewport );
        Assert.Empty( panned.Scene.Shapes );
        Assert.Empty( Pulses( panned ) );
    }

    [Fact]
    public void SpaceWithADragStillMovesABoardWhileLocked( )
    {
        var s = Locked( )
            .Command( CommandNames.ToggleWhiteboard )
            .Key( TestKeys.Space )
            .Press( 400, 300 )
            .Move( 350, 275 )
            .Move( 300, 250 )
            .Release( )
            .Key( TestKeys.Space, pressed: false );

        Assert.Equal( new Vector2( 100, 50 ), s.App.State.Viewport.Offset );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void ANearEraserEndWaitsWhileLockedAndTakesOverOnceTheLockEnds( )
    {
        var s = Locked( );

        s.Send( new StylusProximity( s.App.State.Clock.Timestamp, 42, true, true ) );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );

        s
            .Command( CommandNames.TogglePresenterMode )
            .Move( 200, 200 );

        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void AnEraserHeldAsPresenterModeEndsDoesNotBringItsLaserBack( )
    {
        var s = Scenario
            .Start( LaserWithHeldEraser( ) )
            .Command( CommandNames.TogglePresenterMode )
            .Key( TestKeys.F12 );

        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );

        s
            .Command( CommandNames.TogglePresenterMode )
            .Key( TestKeys.F12, pressed: false );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
    }

    [Fact]
    public void AReloadWhileAnEraserIsHeldKeepsTheHoldAndBringsTheLaserBackWithIt( )
    {
        var s = Scenario
            .Start( LaserWithHeldEraser( ) )
            .Command( CommandNames.TogglePresenterMode )
            .Key( TestKeys.F12 );

        s.App.ApplyConfiguration( s.App.State.Config with { InputHud = new( ) { FadeMs = 100 } } );

        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );

        s.Key( TestKeys.F12, pressed: false );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
    }

    [Fact]
    public void AnEraserHeldAsTheLockStartsGivesItsToolBackWhenReleased( )
    {
        var s = Scenario
            .Start( LaserWithHeldEraser( ) )
            .Key( TestKeys.F12 );

        s.App.ApplyConfiguration( s.App.State.Config with { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.LaserLocked } } );
        s
            .Command( CommandNames.TogglePresenterMode )
            .Key( TestKeys.F12, pressed: false );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
    }

    /// <summary>
    /// An eraser held during a stroke waits for the stroke to end. Presenter mode starting meanwhile keeps that hold as it keeps one already
    /// erasing: the eraser takes over once the stroke ends, and its Laser comes back with what the hold brings back.
    /// </summary>
    [Fact]
    public void AnEraserWaitingForAStrokeAsPresenterModeStartsKeepsItsHoldAndBringsTheLaserBack( )
    {
        var s = Scenario
            .Start( LaserWithHeldEraser( ) )
            .Press( 100, 200 )
            .Move( 200, 200 )
            .Key( TestKeys.F12 )
            .Command( CommandNames.TogglePresenterMode )
            .Release( );

        Assert.Equal( Tool.Eraser, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );

        s.Key( TestKeys.F12, pressed: false );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
    }

    /// <summary>
    /// An eraser that has already taken over keeps erasing as the locked Laser starts, and the lock lets it bring the tool back when it is let
    /// go: the Laser comes with it, and the lock stays.
    /// </summary>
    [Fact]
    public void AnEraserErasingAsTheLockedLaserStartsKeepsErasingAndBringsTheLaserBack( )
    {
        var s = Scenario
            .Start( LockedWithHeldEraser( ) )
            .Key( TestKeys.F12 );

        Assert.Equal( (Tool.Eraser, PresentationMode.None, false), Shown( s ) );

        s.Command( CommandNames.TogglePresenterMode );

        Assert.Equal( (Tool.Eraser, PresentationMode.None, true), Shown( s ) );

        s.Key( TestKeys.F12, pressed: false );

        Assert.Equal( (Tool.Pen, PresentationMode.Laser, true), Shown( s ) );
    }

    /// <summary>
    /// An eraser held during a stroke has not taken over, and the lock never lets it: the locked Laser comes on at once, the stroke's end
    /// brings no eraser, and letting go leaves the Laser and the lock, where an eraser already erasing ends too.
    /// </summary>
    [Fact]
    public void AnEraserWaitingForAStrokeAsTheLockedLaserStartsLeavesTheLaserOn( )
    {
        var s = Scenario
            .Start( LockedWithHeldEraser( ) )
            .Press( 100, 200 )
            .Move( 200, 200 )
            .Key( TestKeys.F12 );

        Assert.Equal( (Tool.Pen, PresentationMode.None, false), Shown( s ) );

        s.Command( CommandNames.TogglePresenterMode );

        Assert.Equal( (Tool.Pen, PresentationMode.Laser, true), Shown( s ) );

        s.Release( );

        Assert.Equal( (Tool.Pen, PresentationMode.Laser, true), Shown( s ) );

        s.Key( TestKeys.F12, pressed: false );

        Assert.Equal( (Tool.Pen, PresentationMode.Laser, true), Shown( s ) );
    }

    [Fact]
    public void CancelingAWaitingEraserHoldAfterUnlockingKeepsTheSession( )
    {
        var s = Scenario
            .Start( LockedWithHeldEraser( ) )
            .Command( CommandNames.ToggleLaserPointer )
            .Press( 100, 200 )
            .Move( 200, 200 )
            .Key( TestKeys.F12 )
            .Command( CommandNames.TogglePresenterMode )
            .Release( );

        Assert.Equal( (Tool.Pen, PresentationMode.Laser, true), Shown( s ) );
        s.Command( CommandNames.TogglePresenterMode );

        var before = s.Session;
        s.Send( new KeyHoldCanceled( 0, KeyCode.F12 ) );
        Assert.Same( before, s.Session );
    }

    [Fact]
    public void ACommandThatWouldChooseAToolOnTheSideKeepsTheToolAndSaysWhy( )
    {
        var s = Locked( );
        Assert.True( s.App.Availability( "note_color_yellow" ).Available );

        s.Command( "note_color_yellow" );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.False( s.App.State.StickyNoteArmed );
        Assert.Equal( LockRefusal, s.App.State.Notices.Text );
    }

    [Fact]
    public void AnOpenedSessionKeepsTheLockedTool( )
    {
        var s = Scenario.Start( Lock( ) );
        s.App.ConfigureSessions( new( "Demonstration", FileOperationsAvailable: true ) );
        s.Command( CommandNames.TogglePresenterMode );
        var opened = Session.Create( "Opened" );
        opened = opened with { Tools = opened.Tools with { CurrentTool = Tool.Highlighter } };

        s.Command( CommandNames.OpenSessionPanel );
        var open = s
            .App.Build( )
            .Single( node => node.Payload is WidgetVisual { Label: "Open…" } ).Bounds.Center;

        s
            .Press( open.X, open.Y )
            .Release( );

        s.Complete( s
            .Effects.OfType<SessionFileRequest>( )
            .Last( ), new SessionFileResolved( opened, true, true, "Opened" ) );

        Assert.Same( opened.Document, s.Session.Document );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
    }

    [Fact]
    public void ACompositorBindingOrDaemonActionIsRefusedLikeAKey( )
    {
        var s = Locked( );

        s.App.ExecuteShortcut( CommandNames.EnterRectangleMode );
        s.App.ExecuteShortcut( CommandNames.HoldEraser );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
        Assert.Equal( LockRefusal, s.App.State.Notices.Text );
    }

    [Fact]
    public void ABoardWithItsOwnPenKeepsTheLockedToolAndLaser( )
    {
        var s = Locked( )
            .Command( CommandNames.ToggleWhiteboard );

        Assert.Equal( BoardId.Whiteboard, s.Scene.Board );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
        Assert.Equal( RefusalReason.ToolLocked, s.App.Availability( CommandNames.EnterRectangleMode ).Reason );
    }

    [Fact]
    public void PassthroughEndsPresenterModeAndItsLockBeforeChoosingItsDrawingTool( )
    {
        var s = Scenario.Start( Lock( ) );
        s.App.PassthroughSupported = true;
        s
            .Command( CommandNames.TogglePresenterMode )
            .Command( CommandNames.TogglePassthrough );

        Assert.Equal( ChromeMode.Passthrough, s.App.State.ChromeMode );
        Assert.True( s.App.Availability( CommandNames.EnterRectangleMode ).Available );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
    }

    /// <summary>
    /// Passthrough ends Presenter mode before it remembers the tool to bring back, so it draws with its own tool rather than the Laser
    /// Presenter mode turned on, and leaving it brings back no Laser: that Laser ended with Presenter mode.
    /// </summary>
    [Theory]
    [InlineData( PresenterToolBehavior.Laser )]
    [InlineData( PresenterToolBehavior.LaserLocked )]
    public void PassthroughFromPresenterModeDrawsWithItsToolAndBringsNoLaserBack( PresenterToolBehavior behavior )
    {
        var passthrough = new PassthroughConfig { DrawTool = PassthroughDrawTool.Highlighter };
        var s = Scenario.Start( new AppConfig { Overlay = new( ) { PresenterToolBehavior = behavior }, Passthrough = passthrough } );
        s.App.PassthroughSupported = true;
        s.Command( CommandNames.TogglePresenterMode );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );

        s.Command( CommandNames.TogglePassthrough );
        Assert.Equal( ChromeMode.Passthrough, s.App.State.ChromeMode );
        Assert.Equal( Tool.Highlighter, s.App.State.Session.Tools.CurrentTool );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );

        s.Command( CommandNames.TogglePassthrough );
        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
    }

    [Fact]
    public void AReloadWhilePresentingTurnsOnAndOffWhatTheSettingsNowAskFor( )
    {
        var off = new PresentationConfig { PresenterClickHighlights = false };
        var s = Scenario
            .Start( new AppConfig { Overlay = off } )
            .Command( CommandNames.TogglePresenterMode );

        Assert.False( s.App.Widgets.IsChecked( CommandNames.ToggleClickHighlights ) );

        var on = off with { PresenterClickHighlights = true, PresenterInputHud = true, PresenterToolBehavior = PresenterToolBehavior.Laser };
        s.App.ApplyConfiguration( s.App.State.Config with { Overlay = on } );

        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleClickHighlights ) );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleInputHud ) );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );

        s.App.ApplyConfiguration( s.App.State.Config with { Overlay = off } );

        Assert.False( s.App.Widgets.IsChecked( CommandNames.ToggleClickHighlights ) );
        Assert.False( s.App.Widgets.IsChecked( CommandNames.ToggleInputHud ) );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
        Assert.Equal( ChromeMode.Presenter, s.App.State.ChromeMode );
    }

    [Fact]
    public void AReloadWhilePresentingLeavesWhatWasChosenByHand( )
    {
        var s = Scenario
            .Start( new AppConfig { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.Laser } } )
            .Command( CommandNames.TogglePresenterMode )
            .Command( CommandNames.ToggleClickHighlights )
            .Command( CommandNames.ToggleLaserPointer );

        var changed = new PresentationConfig { PresenterInputHud = true, PresenterToolBehavior = PresenterToolBehavior.LaserLocked };
        s.App.ApplyConfiguration( s.App.State.Config with { Overlay = changed } );

        Assert.False( s.App.Widgets.IsChecked( CommandNames.ToggleClickHighlights ) );
        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleInputHud ) );
    }

    private static AppConfig LaserWithHeldEraser( ) => new( )
    {
        Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.Laser },
        Keybindings = new AppConfig( ).Keybindings.SetItem( new( "tool.hold-eraser" ), ["F12"] )
    };

    private static AppConfig LockedWithHeldEraser( ) => LaserWithHeldEraser( ) with { Overlay = Lock( ).Overlay };

    /// <summary>The tool, the presentation mode, and whether the lock keeps the Laser and refuses other tools.</summary>
    private static (Tool Tool, PresentationMode Mode, bool Locked) Shown( Scenario s ) =>
        (s.Session.Tools.CurrentTool, s.App.PresentationMode, s.App.State.PresenterToolLocked);

    private static Scenario Zoomed( Scenario s )
    {
        s
            .Command( CommandNames.TogglePresenterMode )
            .Command( CommandNames.ZoomIn );

        s.App.SettleView( );

        return s;
    }

    private static AppConfig Lock( ) => new( ) { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.LaserLocked } };

    private static Scenario Locked( ) => Scenario
        .Start( Lock( ) )
        .Command( CommandNames.TogglePresenterMode );

    private static PresentationVisual[] Pulses( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( )
            .Where( visual => visual.Kind == PresentationKind.Click )
    ];
}
