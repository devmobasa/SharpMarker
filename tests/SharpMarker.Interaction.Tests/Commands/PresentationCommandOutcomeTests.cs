using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Presentation, help, palette and exit commands toggle what the user sees, in both directions.</summary>
public sealed class PresentationCommandOutcomeTests
{
    [Theory]
    [InlineData( "F1" )]
    public void HelpKeyOpensTheHelpCardAndASecondPressClosesIt( string key )
    {
        var s = Scenario.Start( );

        s.PressDefaultKey( CommandNames.ToggleHelp, key );

        Assert.Contains( TestSurfaceNames.Help, s.Surfaces );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner.StartsWith( "help:", StringComparison.Ordinal ) );

        s.PressDefaultKey( CommandNames.ToggleHelp, key );

        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "help:", StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( "F12" )]
    [InlineData( "F4" )]
    public void StatusBarKeyHidesTheStatusBarAndASecondPressShowsIt( string key )
    {
        var s = Scenario.Start( );
        Assert.NotNull( Status( s ) );

        s.PressDefaultKey( CommandNames.ToggleStatusBar, key );

        Assert.False( s.App.State.StatusVisible );
        Assert.Null( Status( s ) );

        s.PressDefaultKey( CommandNames.ToggleStatusBar, key );

        Assert.True( s.App.State.StatusVisible );
        Assert.NotNull( Status( s ) );
    }

    [Theory]
    [InlineData( CommandNames.ToggleLaserPointer, "L", PresentationKind.Laser, 10 )]
    [InlineData( CommandNames.ToggleSpotlight, "Shift+F", PresentationKind.Spotlight, 180 )]
    public void PointerEffectKeyShowsTheEffectAtThePointerStopsDrawingAndASecondPressRemovesIt( string command, string key, PresentationKind kind,
        float radius )
    {
        var s = Scenario
            .Start( )
            .Move( 400, 300 );

        s
            .PressDefaultKey( command, key )
            .Move( 410, 310 );

        var effect = Assert.Single( PointerEffects( s ) );
        Assert.Equal( kind, effect.Kind );
        Assert.Equal( new Point2( 410, 310 ), effect.Position );
        Assert.Equal( radius, effect.Radius );

        s
            .Press( 410, 310 )
            .Move( 480, 360 )
            .Release( );

        Assert.Empty( s.Scene.Shapes );

        s
            .PressDefaultKey( command, key )
            .Move( 420, 320 );

        Assert.Empty( PointerEffects( s ) );
        s
            .Press( 420, 320 )
            .Move( 480, 360 )
            .Release( );

        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void CtrlShiftHShowsAPulseForEachPrimaryPressAndASecondPressStopsThePulses( )
    {
        var s = Scenario.Start( );

        s
            .PressDefaultKey( CommandNames.ToggleClickHighlights, "Ctrl+Shift+H" )
            .Press( 300, 200 );

        var pulse = Assert.Single( Pulses( s ) );
        Assert.Equal( new Point2( 300, 200 ), pulse.Position );
        Assert.Equal( 12, pulse.Radius );
        Assert.Contains( "Click highlights", Status( s )!.Text, StringComparison.Ordinal );

        s
            .Release( )
            .Advance( 600 );

        Assert.Empty( Pulses( s ) );

        s
            .PressDefaultKey( CommandNames.ToggleClickHighlights, "Ctrl+Shift+H" )
            .Press( 350, 250 )
            .Release( );

        Assert.Empty( Pulses( s ) );
        Assert.DoesNotContain( "Click highlights", Status( s )!.Text, StringComparison.Ordinal );
    }

    [Fact]
    public void CtrlQRequestsThatTheOverlayClosesAtOnce( )
    {
        var s = Scenario.Start( );

        s.PressDefaultKey( CommandNames.Exit, "Ctrl+Q" );

        var exit = Assert.Single( s.Effects.OfType<Exit>( ) );
        Assert.Equal( "Requested", exit.Reason );
    }

    [Fact]
    public void AnEscapeWithNothingToCloseClosesTheOverlayAtOnce( )
    {
        var s = Scenario.Start( );

        s.PressDefaultKey( CommandNames.Exit, "Escape" );

        Assert.Equal( "Requested", Assert.Single( s.Effects.OfType<Exit>( ) )
            .Reason );
    }

    [Fact]
    public void EscapeWithSelectKeptByAPresenterLockReloadClosesTheOverlay( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.TogglePresenterMode )
            .Command( CommandNames.EnterSelectMode );

        s.App.ApplyConfiguration( s.App.State.Config with
        {
            Overlay = s.App.State.Config.Overlay with { PresenterToolBehavior = PresenterToolBehavior.LaserLocked }
        } );

        Assert.Equal( RefusalReason.ToolLocked, s.App.Availability( CommandNames.EnterPenMode ).Reason );
        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
        s.Key( TestKeys.Escape );

        Assert.Equal( "Requested", Assert.Single( s.Effects.OfType<Exit>( ) ).Reason );
        Assert.Equal( Tool.Select, s.Session.Tools.CurrentTool );
    }

    // After an Escape closes something, the next Escape within 400 ms is ignored, as in Wayscriber, so a quick double press that
    // closes a menu or a mode leaves the overlay open.
    [Fact]
    public void AnEscapeLessThan400MillisecondsAfterTheLastOneIsIgnored( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterSelectMode )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        s
            .Advance( 399 )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false );

        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
        s
            .Advance( 400 )
            .Key( TestKeys.Escape );

        Assert.Equal( "Requested", Assert.Single( s.Effects.OfType<Exit>( ) ).Reason );
    }

    [Fact]
    public void AnotherKeyBetweenTheEscapesEndsTheGuard( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterSelectMode )
            .Key( TestKeys.Escape )
            .Key( TestKeys.Escape, pressed: false )
            .Key( TestKeys.ArrowLeft )
            .Key( TestKeys.ArrowLeft, pressed: false )
            .Key( TestKeys.Escape );

        Assert.Equal( "Requested", Assert.Single( s.Effects.OfType<Exit>( ) ).Reason );
    }

    [Fact]
    public void AHeldEscapeClosesOnlyWhatItsPressClosed( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterSelectMode )
            .Key( TestKeys.Escape );

        for ( var repeat = 0; repeat < 10; repeat++ )
        {
            s
                .Advance( 40 )
                .Key( TestKeys.Escape, repeat: true );
        }

        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
    }

    [Fact]
    public void CtrlKOpensTheCommandPaletteAndASecondPressClosesIt( )
    {
        var s = Scenario.Start( );

        s.PressDefaultKey( CommandNames.OpenCommandPalette, "Ctrl+K" );

        Assert.Contains( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Contains( s.App.Build( ),
            node => node.Key.Owner.StartsWith( "palette:", StringComparison.Ordinal ) && node.Payload is WidgetVisual { Kind: WidgetKind.Command } );

        s.PressDefaultKey( CommandNames.OpenCommandPalette, "Ctrl+K" );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner.StartsWith( "palette:", StringComparison.Ordinal ) );
    }

    private static StatusVisual? Status( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<StatusVisual>( )
        .SingleOrDefault( );

    private static PresentationVisual[] PointerEffects( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( )
            .Where( visual => visual.Kind != PresentationKind.Click )
    ];

    private static PresentationVisual[] Pulses( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<PresentationVisual>( )
            .Where( visual => visual.Kind == PresentationKind.Click )
    ];
}
