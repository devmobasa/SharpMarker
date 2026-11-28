using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// <c>ui.reducedMotion</c> on, as Wayscriber's reduced_motion: the chrome's animations snap to where they end. Fades show in full for their
/// time and then go, slides jump, the palette opens in place, the text scan stays still and the laser's ink stays solid until it goes. Auto
/// and off keep full motion.
/// </summary>
public sealed partial class ReducedMotionTests
{
    private static readonly Size2 Output = new( 1920, 1080 );

    [Theory]
    [InlineData( ReducedMotion.Auto, false )]
    [InlineData( ReducedMotion.Off, false )]
    [InlineData( ReducedMotion.On, true )]
    public void OnlyOnReducesMotion( ReducedMotion setting, bool reduced )
    {
        Assert.Equal( reduced, new UiConfig { ReducedMotion = setting }.MotionReduced );
    }

    [Fact]
    public void ThePaletteOpensInPlaceWithoutItsThrusters( )
    {
        var s = Scenario
            .Start( Reduced( Scenario.StillToolbar( ) ), size: Output )
            .Command( CommandNames.OpenCommandPalette );

        var place = Scenario
            .Start( Scenario.StillToolbar( new AppConfig { Overlay = new( ) { AnimatePalette = false } } ), size: Output )
            .Command( CommandNames.OpenCommandPalette );

        Assert.Equal( Query( place ).Bounds, Query( s ).Bounds );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is ThrustersVisual );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void TheToolbarDimsAndComesBackAtOnceAfterTheSameIdleTime( )
    {
        var s = Scenario
            .Start( Reduced( ), size: Output )
            .Move( 900, 600 )
            .Advance( 3990 );

        Assert.Equal( 1, ToolbarOpacity( s ) );
        s.Advance( 10 );
        Assert.Equal( 0.55f, ToolbarOpacity( s ) );
        Assert.Null( s.App.NextDelay( ) );

        var pen = s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.ToolbarPen ).Bounds.Center;

        s
            .Move( pen.X, pen.Y )
            .Advance( 0 );

        Assert.Equal( 1, ToolbarOpacity( s ) );
    }

    [Fact]
    public void DodgingChromeJumpsAsideAndWaitsItsWhileBeforeJumpingHome( )
    {
        var time = new ManualTimeProvider( );
        var clock = new InteractionClock( time );
        var dodge = new ChromeDodge( clock ) { Reduced = true };
        var resting = new Rect2( 100, 8, 500, 56 );
        var contact = new DodgeContact( new( 300, 70 ), 43 );

        dodge.Update( clock.Timestamp, resting, Output, contact );

        Assert.Equal( new Vector2( 0, -29 ), dodge.Offset );
        Assert.Null( dodge.NextDeadline );

        dodge.Update( clock.Timestamp, resting, Output, null );
        time.Advance( TimeSpan.FromMilliseconds( 599 ) );
        dodge.Tick( clock.Timestamp, resting, Output, null );
        Assert.Equal( new Vector2( 0, -29 ), dodge.Offset );

        time.Advance( TimeSpan.FromMilliseconds( 1 ) );
        dodge.Tick( clock.Timestamp, resting, Output, null );
        Assert.Equal( default, dodge.Offset );
        Assert.Null( dodge.NextDeadline );
    }

    [Fact]
    public void TheRecognitionChipStaysOpaqueUntilItGoes( )
    {
        var s = DrawCircle( Scenario
                .Start( Reduced( ) )
                .Key( TestKeys.S ) )
            .Release( )
            .Advance( 1100 );

        Assert.Equal( 1, Chip( s, "recognition-chip" ).Opacity );
        Assert.Equal( TimeSpan.FromMilliseconds( 400 ), s.App.NextDelay( ) );
        s.Advance( 399 );
        Assert.Equal( 1, Chip( s, "recognition-chip" ).Opacity );
        s.Advance( 1 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "recognition-chip" );
    }

    [Fact]
    public void TheTextScanStaysStillAndItsResultShowsAtOnceUntilItGoes( )
    {
        var s = Scenario
            .Start( Reduced( Scenario.StillToolbar( new AppConfig { Overlay = new( ) { CopyFlash = false } } ) ) )
            .Key( TestKeys.CtrlShiftX );

        var pixels = new AssetId( new string( 'd', 64 ) );
        s.Complete( Assert.Single( s.Effects.OfType<CaptureBackground>( ) ), new FrozenCaptured( s.Scene.Id, new( pixels, true ), new byte[] { 1 } ) );
        s
            .Press( 100, 100 )
            .Move( 300, 140 )
            .Release( )
            .Advance( 16 );

        var scan = Assert.Single( s.App.Build( ).Select( node => node.Payload ).OfType<TextScanVisual>( ) );
        Assert.True( scan.Still );

        // No frames come while it reads; only the recognition's own deadline may wake the loop.
        Assert.False( s.App.NextDelay( ) <= TimeSpan.FromMilliseconds( 16 ) );

        s
            .Complete( Assert.Single( s.Effects.OfType<RecognizeText>( ) ), new TextRecognized( 12, false ) )
            .Advance( 0 );

        Assert.Equal( 1, Chip( s, "text-scan" ).Opacity );
        Assert.Equal( TimeSpan.FromMilliseconds( 4500 ), s.App.NextDelay( ) );
        s.Advance( 4499 );
        Assert.Equal( 1, Chip( s, "text-scan" ).Opacity );
        s.Advance( 1 );
        Assert.DoesNotContain( "text-scan", s.Surfaces );
    }

    [Fact]
    public void InputHudChipsShowInFullForTheirDisplayAndFadeTimeThenGo( )
    {
        var s = Scenario
            .Start( Reduced( Scenario.StillToolbar( new AppConfig { InputHud = new( ) { Enabled = true } } ) ) )
            .Key( TestKeys.F12 )
            .Advance( 1600 + 349 );

        Assert.Equal( 1, Assert.Single( HudChips( s ) ).Opacity );
        s.Advance( 1 );
        Assert.Empty( HudChips( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void TheLaserTrailStaysSolid( )
    {
        var s = Scenario
            .Start( Reduced( ) )
            .Move( 300, 200 )
            .Command( CommandNames.ToggleLaserPointer )
            .Move( 320, 210 )
            .Move( 340, 220 );

        var laser = Assert.Single( s.App.Build( ).Select( node => node.Payload ).OfType<PresentationVisual>( ),
            visual => visual.Kind == PresentationKind.Laser );
        Assert.False( laser.TrailFades );
        Assert.NotEmpty( laser.Trail );
    }

    [Fact]
    public void LaserInkStaysSolidAndGoesInOneStepAtTheEndOfItsHoldAndFade( )
    {
        const int Gone = LaserValues.DefaultHoldMs + LaserValues.DefaultFadeMs;
        var s = Scenario
            .Start( Reduced( Scenario.StillToolbar( ) ) )
            .Command( CommandNames.ToggleLaserPointer )
            .Press( 300, 300 )
            .Move( 340, 310 )
            .Move( 380, 320 )
            .Release( )
            .Advance( 200 );

        Assert.Equal( TimeSpan.FromMilliseconds( Gone - 200 ), s.App.NextDelay( ) );
        s.Advance( Gone - 201 );
        Assert.Equal( 1, LaserInk( s ).Opacity );
        s.Advance( 1 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == LaserInkValues.Kind );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void TheBoardPeekStripShowsWhereItRestsWithoutSliding( )
    {
        var s = Scenario
            .Start( Reduced( Scenario.StillToolbar( ) ) )
            .Command( CommandNames.ToggleWhiteboard )
            .Command( CommandNames.ReturnToTransparent )
            .Key( TestKeys.F3 )
            .Advance( 260 );

        var strip = Assert.Single( s.App.Build( ), node => node.Key.Owner == "peek:strip" );
        Assert.Equal( 8, strip.Bounds.Top );
    }

    [Fact]
    public void AReloadTurnsReducedMotionOnAndOffForTheNextAnimations( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( ), size: Output );
        s.App.ApplyConfiguration( Reduced( s.App.State.Config ) );
        s.Command( CommandNames.OpenCommandPalette );
        Assert.DoesNotContain( s.App.Build( ), node => node.Payload is ThrustersVisual );

        s.Key( TestKeys.Escape );
        s.App.ApplyConfiguration( s.App.State.Config with { Ui = new( ) } );

        s.Command( CommandNames.OpenCommandPalette );
        Assert.Contains( s.App.Build( ), node => node.Payload is ThrustersVisual );
    }

    private static AppConfig Reduced( AppConfig? config = null )
    {
        config ??= new( );

        return config with { Ui = config.Ui with { ReducedMotion = ReducedMotion.On } };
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

    private static DisplayNode Query( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == "palette:query" );

    private static float ToolbarOpacity( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.ToolbarPen ).Opacity;

    private static PresentationVisual LaserInk( Scenario s ) => Assert.IsType<PresentationVisual>( s
        .App.Build( )
        .Single( node => node.Key.Owner == LaserInkValues.Kind )
        .Payload );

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
}
