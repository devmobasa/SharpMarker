using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// <c>ui.reducedMotion</c> changed by a reload in the middle of each animation it touches: nothing is left half-way without a frame to
/// finish it, and every deadline still due is still asked for, as the owner loop wakes only for one.
/// </summary>
public sealed class ReducedMotionChangeTests
{
    private static readonly Size2 Output = new( 1920, 1080 );

    private static readonly AssetId Pixels = new( new string( 'd', 64 ) );

    [Fact]
    public void AResultThatComesAfterMotionReturnsToAStilledScanStillShows( )
    {
        var s = Reading( Reduced( Scenario.StillToolbar( ) ) )
            .Advance( 16 );

        Motion( s, ReducedMotion.Off );
        s.Complete( Assert.Single( s.Effects.OfType<RecognizeText>( ) ), new TextRecognized( 12, false ) );

        Assert.True( s.App.NextDelay( ) <= TimeSpan.FromMilliseconds( 16 ) );
        s.Advance( 1300 );
        Assert.Equal( "Copied 12 characters", Chip( s, "text-scan" ).Label );
    }

    [Fact]
    public void MotionReducedMidScanStillsTheBandAndShowsTheResultAtOnce( )
    {
        var s = Reading( Scenario.StillToolbar( ) )
            .Advance( 100 );

        Motion( s, ReducedMotion.On );
        s.Complete( Assert.Single( s.Effects.OfType<RecognizeText>( ) ), new TextRecognized( 12, false ) );
        s.Advance( 0 );

        Assert.Equal( 1, Chip( s, "text-scan" ).Opacity );

        // The sweep's frame already due comes once more; then the chip waits for its end alone.
        s.Advance( 12 );
        Assert.Equal( TimeSpan.FromMilliseconds( 4488 ), s.App.NextDelay( ) );
    }

    [Fact]
    public void ASnappedToolbarFadeStaysWhereItSnappedWhenMotionReturns( )
    {
        var s = Scenario
            .Start( Reduced( ), size: Output )
            .Move( 900, 600 )
            .Advance( 4000 );

        Assert.Equal( 0.55f, ToolbarOpacity( s ) );

        Motion( s, ReducedMotion.Off );

        Assert.Equal( 0.55f, ToolbarOpacity( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void AToolbarFadeUnderWayFinishesWhenMotionIsReduced( )
    {
        var s = Scenario
            .Start( new AppConfig( ), size: Output )
            .Move( 900, 600 )
            .Advance( 4000 )
            .Advance( 100 );

        Motion( s, ReducedMotion.On );

        Assert.Equal( 0.55f, ToolbarOpacity( s ) );
    }

    [Fact]
    public void ADodgeThatJumpedStaysAsideWhenMotionReturns( )
    {
        var time = new ManualTimeProvider( );
        var clock = new InteractionClock( time );
        var dodge = new ChromeDodge( clock ) { Reduced = true };
        var resting = new Rect2( 100, 8, 500, 56 );
        var contact = new DodgeContact( new( 300, 70 ), 43 );
        dodge.Update( clock.Timestamp, resting, Output, contact );

        dodge.Reduced = false;
        dodge.Update( clock.Timestamp, resting, Output, contact );

        Assert.Equal( new Vector2( 0, -29 ), dodge.Offset );
        Assert.Null( dodge.NextDeadline );
    }

    [Fact]
    public void ADodgeSlidingWhenMotionIsReducedEndsWhereItWasGoing( )
    {
        var time = new ManualTimeProvider( );
        var clock = new InteractionClock( time );
        var dodge = new ChromeDodge( clock );
        var resting = new Rect2( 100, 8, 500, 56 );
        var contact = new DodgeContact( new( 300, 70 ), 43 );
        dodge.Update( clock.Timestamp, resting, Output, contact );
        time.Advance( TimeSpan.FromMilliseconds( 50 ) );

        dodge.Reduced = true;
        dodge.Tick( clock.Timestamp, resting, Output, contact );

        Assert.Equal( new Vector2( 0, -29 ), dodge.Offset );
    }

    [Fact]
    public void ABoardPeekStripThatAppearedAtRestStaysThereWhenMotionReturns( )
    {
        var s = Peeking( Reduced( Scenario.StillToolbar( ) ) )
            .Advance( 16 );

        Motion( s, ReducedMotion.Off );

        Assert.Equal( 8, StripTop( s ) );
    }

    [Fact]
    public void ABoardPeekStripSlidingWhenMotionIsReducedComesToRest( )
    {
        var s = Peeking( Scenario.StillToolbar( ) );

        Motion( s, ReducedMotion.On );

        Assert.Equal( 8, StripTop( s ) );
    }

    [Fact]
    public void ARecognitionChipStillGoesAtItsTimeWhicheverWayMotionChanges( )
    {
        var s = DrawCircle( Scenario
                .Start( Reduced( ) )
                .Key( TestKeys.S ) )
            .Release( )
            .Advance( 1200 );

        Motion( s, ReducedMotion.Off );

        Assert.True( s.App.NextDelay( ) <= TimeSpan.FromMilliseconds( 300 ) );
        s
            .Wait( 300 )
            .Advance( 0 );

        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "recognition-chip" );
    }

    [Fact]
    public void InputHudChipsHeldOpaqueStayOpaqueWhenMotionReturns( )
    {
        var s = Scenario
            .Start( Reduced( Scenario.StillToolbar( new AppConfig { InputHud = new( ) { Enabled = true } } ) ) )
            .Key( TestKeys.F12 )
            .Advance( 1700 );

        Assert.Equal( 1, Assert.Single( HudChips( s ) ).Opacity );

        Motion( s, ReducedMotion.Off );

        Assert.Equal( TimeSpan.FromMilliseconds( 250 ), s.App.NextDelay( ) );
        Assert.Equal( 1, Assert.Single( HudChips( s ) ).Opacity );
        s.Advance( 250 );
        Assert.Empty( HudChips( s ) );

        s
            .Key( TestKeys.F12 )
            .Advance( 1700 );

        Assert.InRange( Assert.Single( HudChips( s ) ).Opacity, 0.1f, 0.9f );
    }

    [Fact]
    public void SolidLaserInkStaysSolidWhenMotionReturnsAndNewInkFades( )
    {
        var s = LaserStroke( Reduced( Scenario.StillToolbar( ) ) )
            .Advance( LaserValues.DefaultHoldMs + 100 );

        Assert.Equal( 1, LaserInk( s ).Opacity );

        Motion( s, ReducedMotion.Off );

        Assert.Equal( 1, LaserInk( s ).Opacity );
        Assert.Equal( TimeSpan.FromMilliseconds( LaserValues.DefaultFadeMs - 100 ), s.App.NextDelay( ) );
        s.Advance( LaserValues.DefaultFadeMs - 100 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == LaserInkValues.Kind );

        s
            .Press( 300, 300 )
            .Move( 340, 310 )
            .Release( )
            .Advance( LaserValues.DefaultHoldMs + 100 );

        Assert.InRange( LaserInk( s ).Opacity, 0.1f, 0.9f );
    }

    [Fact]
    public void ASolidLaserTrailKeepsItsStyleUntilANewTrailStarts( )
    {
        var s = Scenario
            .Start( Reduced( ) )
            .Move( 300, 200 )
            .Command( CommandNames.ToggleLaserPointer )
            .Move( 320, 210 );

        Motion( s, ReducedMotion.Off );
        Assert.False( Laser( s ).TrailFades );
        s.Advance( 150 );
        Assert.Empty( Laser( s ).Trail );
        s.Move( 340, 220 );

        Assert.True( Laser( s ).TrailFades );
    }

    [Fact]
    public void APaletteLandingEndsOnReloadBeforeAnotherFrame( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ), size: Output )
            .Command( CommandNames.OpenCommandPalette )
            .Advance( 100 );

        Motion( s, ReducedMotion.On );

        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is ThrustersVisual );
        Assert.Null( s.App.NextDelay( ) );

        Motion( s, ReducedMotion.Off );
        s
            .Key( TestKeys.Escape )
            .Command( CommandNames.OpenCommandPalette );

        Assert.Contains( s.App.Build( ), node => node.Payload is ThrustersVisual );
        Assert.NotNull( s.App.NextDelay( ) );
    }

    private static AppConfig Reduced( AppConfig? config = null )
    {
        config ??= new( );

        return config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.On } };
    }

    private static void Motion( Scenario s, ReducedMotion motion ) =>
        s.App.ApplyConfiguration( s.App.State.Config with { Ui = s.App.State.Config.Ui with { ReducedMotion = motion } } );

    private static Scenario Reading( AppConfig config )
    {
        var s = Scenario
            .Start( config with { Overlay = config.Overlay with { CopyFlash = false } } )
            .Key( TestKeys.CtrlShiftX );

        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( Pixels, true ), new byte[] { 1 } ) );

        return s
            .Press( 100, 100 )
            .Move( 300, 140 )
            .Release( );
    }

    private static Scenario Peeking( AppConfig config ) => Scenario
        .Start( config )
        .Command( CommandNames.ToggleWhiteboard )
        .Command( CommandNames.ReturnToTransparent )
        .Key( TestKeys.F3 )
        .Advance( 260 );

    private static Scenario LaserStroke( AppConfig config )
    {
        var s = Scenario
            .Start( config )
            .Command( CommandNames.ToggleLaserPointer )
            .Press( 300, 300 );

        for ( var step = 1; step <= 10; step++ )
        {
            s.Move( 300 + step * 10, 300 + step * 2 );
        }

        return s.Release( );
    }

    private static Scenario DrawCircle( Scenario s )
    {
        s.Press( 460, 300 );
        for ( var index = 1; index <= 96; index++ )
        {
            var angle = Math.Tau * index / 96;
            s.Move( ( float ) (400 + 60 * Math.Cos( angle )), ( float ) (300 + 60 * Math.Sin( angle )) );
        }

        return s;
    }

    private static float StripTop( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == "peek:strip" ).Bounds.Top;

    private static float ToolbarOpacity( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.ToolbarPen ).Opacity;

    private static ChipVisual Chip( Scenario s, string owner ) => Assert.IsType<ChipVisual>( s
        .App.Build( )
        .Single( node => node.Key.Owner == owner )
        .Payload );

    private static ChipVisual[] HudChips( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "input-hud:", StringComparison.Ordinal ) )
            .Select( node => node.Payload )
            .OfType<ChipVisual>( )
    ];

    private static PresentationVisual LaserInk( Scenario s ) => Assert.IsType<PresentationVisual>( s
        .App.Build( )
        .Single( node => node.Key.Owner == LaserInkValues.Kind )
        .Payload );

    private static PresentationVisual Laser( Scenario s ) =>
        Assert.Single( s.App.Build( ).Select( node => node.Payload ).OfType<PresentationVisual>( ), visual => visual.Kind == PresentationKind.Laser );
}
