using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Presenter and Focus mode hide the toolbar, the status line and the zoom pill without changing what is configured to show, and bring back
/// exactly what showed before.
/// </summary>
public sealed class ChromeModeTests
{
    [Fact]
    public void CtrlShiftMPresentsWithoutChromeAndWithClickHighlightsAndASecondPressRestoresBoth( )
    {
        var s = Scenario.Start( );
        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );
        Assert.NotEmpty( Status( s )!.Segments );

        s.PressDefaultKey( CommandNames.TogglePresenterMode, "Ctrl+Shift+M" );

        Assert.Equal( ChromeMode.Presenter, s.App.State.ChromeMode );
        Assert.Empty( ToolbarControls( s ) );
        Assert.Null( Status( s ) );
        Assert.Equal( "Presenter mode · Ctrl+Shift+M to leave", Toast( s ) );

        // What is configured to show is unchanged, and nothing is saved.
        Assert.True( s.App.State.Toolbar.Visible );
        Assert.True( s.App.State.StatusVisible );
        Assert.Empty( s.Effects.OfType<SaveToolbar>( ) );

        // The tool stays; its presses draw and pulse.
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        s.Press( 300, 200 );
        Assert.Single( Pulses( s ) );
        s
            .Move( 360, 240 )
            .Release( )
            .Advance( 600 );

        Assert.Single( s.Scene.Shapes );

        s.PressDefaultKey( CommandNames.TogglePresenterMode, "Ctrl+Shift+M" );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );
        Assert.Equal( "Presenter mode off", Status( s )!.Notice );
        Assert.NotEmpty( Status( s )!.Segments );
        s
            .Press( 300, 200 )
            .Release( );

        Assert.Empty( Pulses( s ) );
        Assert.Empty( s.Effects.OfType<SaveToolbar>( ) );
    }

    [Fact]
    public void PresenterModeClosesHelpAndKeepsTheLaserPointer( )
    {
        var s = Scenario
            .Start( )
            .Move( 400, 300 );

        s
            .PressDefaultKey( CommandNames.ToggleLaserPointer, "L" )
            .PressDefaultKey( CommandNames.ToggleHelp, "F1" );

        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );

        s.PressDefaultKey( CommandNames.TogglePresenterMode, "Ctrl+Shift+M" );

        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        Assert.Equal( ChromeMode.Presenter, s.App.State.ChromeMode );
        Assert.Contains( s.App.Build( ), node => node.Payload is PresentationVisual { Kind: PresentationKind.Laser } );
    }

    [Fact]
    public void ClickHighlightsAlreadyOnStayOnAfterPresenting( )
    {
        var s = Scenario.Start( );
        s.PressDefaultKey( CommandNames.ToggleClickHighlights, "Ctrl+Shift+H" );

        s
            .Command( CommandNames.TogglePresenterMode )
            .Command( CommandNames.TogglePresenterMode )
            .Press( 300, 200 );

        Assert.Single( Pulses( s ) );
    }

    [Fact]
    public void ClickHighlightsTurnedOffAndOnAgainWhilePresentingStayOnAfterwards( )
    {
        var s = Scenario.Start( );

        s
            .Command( CommandNames.TogglePresenterMode )
            .PressDefaultKey( CommandNames.ToggleClickHighlights, "Ctrl+Shift+H" )
            .PressDefaultKey( CommandNames.ToggleClickHighlights, "Ctrl+Shift+H" );

        s
            .Command( CommandNames.TogglePresenterMode )
            .Press( 300, 200 );

        Assert.Single( Pulses( s ) );
    }

    [Fact]
    public void FocusModeHidesTheChromeAndTheZoomPillAndKeepsPresentationAidsAsTheyAre( )
    {
        var s = Scenario
            .Start( )
            .Move( 400, 300 )
            .Command( CommandNames.ZoomIn );

        s.App.SettleView( );
        s.PressDefaultKey( CommandNames.ToggleSpotlight, "Shift+F" );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner.StartsWith( TestNodeNames.ZoomPill, StringComparison.Ordinal ) );

        s.Command( CommandNames.ToggleFocusMode );

        Assert.Equal( ChromeMode.Focus, s.App.State.ChromeMode );
        Assert.Empty( ToolbarControls( s ) );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( TestNodeNames.ZoomPill, StringComparison.Ordinal ) );

        // Focus mode has no key, so its notice names the toolbar's, which leaves it too.
        Assert.Equal( "Focus mode · F9 to leave", Toast( s ) );
        Assert.Contains( s.App.Build( ), node => node.Payload is PresentationVisual { Kind: PresentationKind.Spotlight } );
        s
            .Press( 400, 300 )
            .Release( );

        Assert.Empty( Pulses( s ) );

        s.Command( CommandNames.ToggleFocusMode );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner.StartsWith( TestNodeNames.ZoomPill, StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( CommandNames.ToggleToolbar, "Shift+F9" )]
    [InlineData( CommandNames.CycleToolbarDisplay, "Ctrl+F9" )]
    [InlineData( CommandNames.FocusToolbar, "Shift+F8" )]
    [InlineData( CommandNames.ToggleStatusBar, "F12" )]
    public void AChromeKeyLeavesTheModeAndBringsBackWhatShowedBefore( string command, string key )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.ToggleFocusMode );

        s.PressDefaultKey( command, key );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.True( s.App.State.Toolbar.Visible );
        Assert.Equal( ToolbarDisplay.Full, s.App.State.Toolbar.Display );
        Assert.True( s.App.State.StatusVisible );
        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );
        Assert.NotEmpty( Status( s )!.Segments );
    }

    public static TheoryData<string, string, bool, ToolbarDisplay> HiddenToolbars( )
    {
        var data = new TheoryData<string, string, bool, ToolbarDisplay>( );
        foreach ( var (command, key) in new[] { ("toggle_toolbar", "Shift+F9"), ("cycle_toolbar_display", "Ctrl+F9"), ("focus_toolbar", "Shift+F8") } )
        {
            data.Add( command, key, false, ToolbarDisplay.Full );
            data.Add( command, key, false, ToolbarDisplay.Micro );
            data.Add( command, key, false, ToolbarDisplay.Hidden );
            data.Add( command, key, true, ToolbarDisplay.Hidden );
            data.Add( command, key, true, ToolbarDisplay.Micro );
        }

        return data;
    }

    [Theory]
    [MemberData( nameof( HiddenToolbars ) )]
    public void AToolbarKeyInAModeShowsTheToolbarInFullHoweverItWasHiddenBefore( string command, string key, bool visible, ToolbarDisplay display )
    {
        var s = Scenario
            .Start( new AppConfig { Toolbar = new( ) { Visible = visible, Display = display } } )
            .Command( CommandNames.TogglePresenterMode );

        s.PressDefaultKey( command, key );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.True( s.App.State.Toolbar.Visible );
        Assert.Equal( ToolbarDisplay.Full, s.App.State.Toolbar.Display );
        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );
        Assert.True( s
            .Effects.OfType<SaveToolbar>( )
            .Last( )
            .Config.Visible );
    }

    [Theory]
    [InlineData( CommandNames.ToggleToolbar, "Shift+F9" )]
    [InlineData( CommandNames.CycleToolbarDisplay, "Ctrl+F9" )]
    [InlineData( CommandNames.FocusToolbar, "Shift+F8" )]
    public void WithTheToolbarDisabledAToolbarKeyStillLeavesAMode( string command, string key )
    {
        var s = Scenario
            .Start( new AppConfig { Toolbar = new( ) { Enabled = false } } )
            .Command( CommandNames.ToggleFocusMode );

        s.PressDefaultKey( command, key );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.Equal( "Focus mode off", Status( s )!.Notice );
    }

    [Fact]
    public void HelpOpenWhenAModeEndsNoLongerChecksIt( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.TogglePresenterMode );

        s
            .PressDefaultKey( CommandNames.ToggleHelp, "F1" )
            .Text( "Presenter" );

        Assert.True( HelpRow( s, "Presenter mode" )
            .Checked );

        s.PressDefaultKey( CommandNames.TogglePresenterMode, "Ctrl+Shift+M" );

        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
        Assert.False( HelpRow( s, "Presenter mode" )
            .Checked );
    }

    private static WidgetVisual HelpRow( Scenario s, string label ) => s
        .App.Build( )
        .Where( node => node.Key.Owner.StartsWith( "help:", StringComparison.Ordinal ) )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .First( visual => visual.Label == label && visual.Checked is not null );

    [Fact]
    public void ADragOfTheToolbarIsCanceledWhenAModeHidesIt( )
    {
        var s = Scenario.Start( );
        var grip = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.ToolbarGrip ).Bounds.Center;

        var position = (s.App.State.Toolbar.PositionX, s.App.State.Toolbar.PositionY);
        s
            .Press( grip.X, grip.Y )
            .Move( grip.X + 80, grip.Y + 120 );

        s
            .Command( CommandNames.TogglePresenterMode )
            .Move( grip.X + 300, grip.Y + 260 )
            .Release( );

        Assert.Equal( position, (s.App.State.Toolbar.PositionX, s.App.State.Toolbar.PositionY) );
        Assert.Empty( s.Effects.OfType<SaveToolbar>( ) );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void TheHiddenZoomPillLeavesTheNoticeTheWholeBand( )
    {
        var s = Scenario
            .Start( size: new( 400, 600 ) )
            .Command( CommandNames.ZoomIn );

        s.App.SettleView( );

        s.Command( CommandNames.TogglePresenterMode );

        // The mode's own notice is a toast at the band's right end; once it closes, a notice told after it has the whole band.
        s.Advance( 8100 );
        s.App.Tell( "Presenter mode · Ctrl+Shift+M to leave" );

        var notice = Assert.Single( Status( s )!.Parts );
        Assert.Equal( "Presenter mode · Ctrl+Shift+M to leave", notice.Segment.Label );

        // The pill would start 232 px from the right edge.
        Assert.True( notice.Hit.Right > 400 - 232 );
    }

    [Fact]
    public void TheStatusBarKeyInAModeShowsAStatusBarThatWasHiddenBefore( )
    {
        var s = Scenario
            .Start( new AppConfig { Overlay = new( ) { ShowStatusBar = false } } )
            .Command( CommandNames.ToggleFocusMode );

        s.PressDefaultKey( CommandNames.ToggleStatusBar, "F12" );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.True( s.App.State.StatusVisible );
        Assert.NotEmpty( Status( s )!.Segments );
    }

    [Fact]
    public void FocusModeWithNoChromeShowingShowsTheToolbarAndTheStatusBar( )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Visible = false }, Overlay = new( ) { ShowStatusBar = false, ShowFloatingBadge = false } } );
        Assert.Empty( ToolbarControls( s ) );

        s.Command( CommandNames.ToggleFocusMode );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.True( s.App.State.StatusVisible );
        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );
        Assert.True( Assert.Single( s.Effects.OfType<SaveToolbar>( ) )
            .Config.Visible );
    }

    [Fact]
    public void ChoosingTheOtherModeSwitchesToIt( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.TogglePresenterMode );

        s.Command( CommandNames.ToggleFocusMode );

        Assert.Equal( ChromeMode.Focus, s.App.State.ChromeMode );
        Assert.Empty( ToolbarControls( s ) );
        s
            .Press( 300, 200 )
            .Release( );

        Assert.Empty( Pulses( s ) );

        s.Command( CommandNames.TogglePresenterMode );

        Assert.Equal( ChromeMode.Presenter, s.App.State.ChromeMode );
    }

    [Fact]
    public void HidingTheOverlayLeavesTheModeSoTheNextShowingHasItsChrome( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.TogglePresenterMode );

        s.App.Suspend( );

        Assert.Equal( ChromeMode.None, s.App.State.ChromeMode );
        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );
        s
            .Press( 300, 200 )
            .Release( );

        Assert.Empty( Pulses( s ) );
    }

    private static string[] ToolbarControls( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Payload is WidgetVisual { Kind: not WidgetKind.Panel } && node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) )
            .Select( node => node.Key.Owner )
    ];

    private static StatusVisual? Status( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<StatusVisual>( )
        .SingleOrDefault( );

    /// <summary>The message of the mode's toast, which offers its Exit or Restore button.</summary>
    private static string? Toast( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == "chrome-mode:label" )
        .Select( node => node.Payload )
        .OfType<WidgetVisual>( )
        .SingleOrDefault( )?.Label;

    private static PresentationVisual[] Pulses( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( )
            .Where( visual => visual.Kind == PresentationKind.Click )
    ];
}
