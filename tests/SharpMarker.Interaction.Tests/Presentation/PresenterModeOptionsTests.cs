using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Presenter mode as its <c>overlay.presenter…</c> settings, Wayscriber's presenter_mode options, set it: what it hides, whether help
/// closes, what it turns on and gives back, what it does to the tool, and whether it says so.
/// </summary>
public sealed class PresenterModeOptionsTests
{
    [Fact]
    public void AKeptStatusLineAndToolbarStayAndTheStatusKeyTogglesTheLineWithoutLeaving( )
    {
        var s = Present( new( ) { PresenterHideStatusBar = false, PresenterHideToolbar = false } );

        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );
        Assert.NotEmpty( Status( s )!.Segments );
        Assert.True( Pulses( s.Press( 300, 200 ) ).Length == 1 );

        s
            .Release( )
            .Command( CommandNames.ToggleStatusBar );

        Assert.Equal( ChromeMode.Presenter, s.App.State.ChromeMode );
        Assert.False( s.App.State.StatusVisible );
    }

    [Fact]
    public void TheMicroToolbarLeavesTheRestoreChipAndLeavingShowsTheToolbarAsItWas( )
    {
        var s = Present( new( ) { PresenterToolbarMode = PresenterToolbar.Micro } );

        Assert.Equal( ["toolbar:recover"], ToolbarControls( s ) );
        Assert.Equal( ToolbarDisplay.Full, s.App.State.Toolbar.Display );

        s.Command( CommandNames.TogglePresenterMode );

        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );
        Assert.Empty( s.Effects.OfType<SaveToolbar>( ) );
    }

    [Fact]
    public void AHiddenToolbarStaysHiddenWithTheMicroToolbar( )
    {
        var s = Scenario
            .Start( new AppConfig { Overlay = new( ) { PresenterToolbarMode = PresenterToolbar.Micro } } )
            .Command( CommandNames.ToggleToolbar )
            .Command( CommandNames.TogglePresenterMode );

        Assert.Empty( ToolbarControls( s ) );
    }

    [Fact]
    public void HelpStaysOpenWhenItIsKeptWhileOtherMenusClose( )
    {
        var s = Scenario
            .Start( new AppConfig { Overlay = new( ) { PresenterCloseHelp = false } } )
            .Command( CommandNames.ToggleHelp );

        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );

        s.Command( CommandNames.TogglePresenterMode );

        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
        Assert.Equal( ChromeMode.Presenter, s.App.State.ChromeMode );
    }

    [Fact]
    public void ClickHighlightsCanBeLeftAsTheyAre( )
    {
        var s = Present( new( ) { PresenterClickHighlights = false } )
            .Press( 300, 200 );

        Assert.Empty( Pulses( s ) );
    }

    [Fact]
    public void TheInputHudComesOnWhilePresentingAndGoesWithoutBeingSaved( )
    {
        var s = Present( new( ) { PresenterInputHud = true } );

        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleInputHud ) );
        s.App.ApplyConfiguration( s.App.State.Config with { InputHud = new( ) { FadeMs = 100 } } );
        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleInputHud ) );

        s.Command( CommandNames.TogglePresenterMode );

        Assert.False( s.App.Widgets.IsChecked( CommandNames.ToggleInputHud ) );
        Assert.Empty( s.Effects.OfType<SaveOverlayPreferences>( ) );
    }

    [Fact]
    public void AnInputHudChosenWhilePresentingStaysChosenAfterwards( )
    {
        var s = Present( new( ) { PresenterInputHud = true } )
            .Command( CommandNames.ToggleInputHud )
            .Command( CommandNames.ToggleInputHud )
            .Command( CommandNames.TogglePresenterMode );

        Assert.True( s.App.Widgets.IsChecked( CommandNames.ToggleInputHud ) );
    }

    [Fact]
    public void TheLaserComesOnWhilePresentingAndGoesAfterwardsWhileOtherToolsStayFree( )
    {
        var s = Present( new( ) { PresenterToolBehavior = PresenterToolBehavior.Laser } );

        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
        s
            .Move( 300, 200 )
            .Press( 300, 200 )
            .Move( 360, 240 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
        Assert.True( s.App.Availability( CommandNames.EnterRectangleMode ).Available );

        s.Command( CommandNames.TogglePresenterMode );

        Assert.Equal( PresentationMode.None, s.App.PresentationMode );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void TheSpotlightAlreadyOnStaysAndALaserChosenWhilePresentingStaysAfterwards( )
    {
        var spotlit = Scenario
            .Start( new AppConfig { Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.Laser } } )
            .Command( CommandNames.ToggleSpotlight )
            .Command( CommandNames.TogglePresenterMode );

        Assert.Equal( PresentationMode.Spotlight, spotlit.App.PresentationMode );

        var chosen = Present( new( ) { PresenterToolBehavior = PresenterToolBehavior.Laser } )
            .Command( CommandNames.ToggleLaserPointer )
            .Command( CommandNames.ToggleLaserPointer )
            .Command( CommandNames.TogglePresenterMode );

        Assert.Equal( PresentationMode.Laser, chosen.App.PresentationMode );
    }

    [Fact]
    public void TheLockedLaserRefusesOtherToolsAndItsPressesOnlyRingWhateverTheButton( )
    {
        var config = new AppConfig
        {
            Overlay = new( ) { PresenterToolBehavior = PresenterToolBehavior.LaserLocked },
            Drawing = new( ) { DragTools = new( ) { Right = new( ) { DragTool = DragTool.Rectangle } } }
        };

        var s = Scenario
            .Start( config )
            .Command( CommandNames.TogglePresenterMode );

        var refusal = s.App.Availability( CommandNames.EnterRectangleMode );
        Assert.Equal( RefusalReason.ToolLocked, refusal.Reason );
        Assert.Equal( "Presenter mode keeps the Laser; leave it to choose another tool", refusal.Text );
        Assert.False( s.App.Availability( PresetSlotCommands.Apply( 1 ) ).Available );
        Assert.True( s.App.Availability( CommandNames.ToggleSpotlight ).Available );

        // The Laser keeps its fading ink, as in Wayscriber's locked presenter mode, and leaves nothing in the drawing.
        s
            .Press( 300, 200 )
            .Move( 360, 240 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == LaserInkValues.Kind );
        s.Advance( 600 );

        // With the Laser off the pointer only rings, as Wayscriber's highlight tool does.
        s
            .Command( CommandNames.ToggleLaserPointer )
            .Press( 300, 200 )
            .Move( 360, 240 )
            .Release( )
            .Press( 400, 300, button: MouseButton.Right )
            .Move( 460, 340 )
            .Release( button: MouseButton.Right );

        Assert.Empty( s.Scene.Shapes );
        Assert.Equal( 2, Pulses( s ).Length );

        s
            .Command( CommandNames.TogglePresenterMode )
            .Press( 300, 200 )
            .Move( 360, 240 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
        Assert.True( s.App.Availability( CommandNames.EnterRectangleMode ).Available );
    }

    [Fact]
    public void WithoutItsNoticePresenterModeComesAndGoesSilently( )
    {
        var s = Present( new( ) { PresenterNotice = false } );

        Assert.Null( s.App.State.Notices.Text );
        Assert.DoesNotContain( "chrome-mode", s.Surfaces );
        Assert.Contains( "chrome-mode", Present( new( ) ).Surfaces );

        s.Command( CommandNames.TogglePresenterMode );

        Assert.Null( s.App.State.Notices.Text );
    }

    [Fact]
    public void AReloadWhilePresentingShowsWhatTheNewOptionsKeep( )
    {
        var s = Present( new( ) );
        Assert.Empty( ToolbarControls( s ) );

        s.App.ApplyConfiguration( s.App.State.Config with { Overlay = new( ) { PresenterHideToolbar = false, PresenterHideStatusBar = false } } );

        Assert.Equal( ChromeMode.Presenter, s.App.State.ChromeMode );
        Assert.Contains( TestNodeNames.ToolbarPen, ToolbarControls( s ) );
        Assert.NotEmpty( Status( s )!.Segments );
    }

    private static Scenario Present( PresentationConfig options ) => Scenario
        .Start( new AppConfig { Overlay = options } )
        .Command( CommandNames.TogglePresenterMode );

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

    private static PresentationVisual[] Pulses( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( )
            .Where( visual => visual.Kind == PresentationKind.Click )
    ];
}
