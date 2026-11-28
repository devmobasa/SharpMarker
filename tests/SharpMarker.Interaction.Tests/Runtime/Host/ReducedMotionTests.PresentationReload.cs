using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class ReducedMotionTests
{
    [Fact]
    public void AnInputHudFadeSnappedMidwayNeverResumes( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( new AppConfig { InputHud = new( ) { Enabled = true } } ) )
            .Key( TestKeys.F12 )
            .Advance( 1700 );

        Assert.InRange( Assert.Single( HudChips( s ) ).Opacity, 0.1f, 0.9f );

        s.App.ApplyConfiguration( Reduced( s.App.State.Config ) );
        Assert.Equal( 1, Assert.Single( HudChips( s ) ).Opacity );
        s.Advance( 0 );
        Assert.Equal( TimeSpan.FromMilliseconds( 250 ), s.App.NextDelay( ) );

        RestoreMotion( s );
        Assert.Equal( 1, Assert.Single( HudChips( s ) ).Opacity );
        s.Advance( 249 );
        Assert.Equal( 1, Assert.Single( HudChips( s ) ).Opacity );
        s.Advance( 1 );
        Assert.Empty( HudChips( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void LaserInkSnappedMidFadeNeverResumesFading( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Command( CommandNames.ToggleLaserPointer )
            .Press( 300, 300 )
            .Move( 340, 310 )
            .Move( 380, 320 )
            .Release( )
            .Advance( LaserValues.DefaultHoldMs + 100 );

        Assert.InRange( LaserInk( s ).Opacity, 0.1f, 0.9f );

        s.App.ApplyConfiguration( Reduced( s.App.State.Config ) );
        Assert.Equal( 1, LaserInk( s ).Opacity );
        s.Advance( 0 );
        Assert.Equal( TimeSpan.FromMilliseconds( LaserValues.DefaultFadeMs - 100 ), s.App.NextDelay( ) );

        RestoreMotion( s );
        Assert.Equal( 1, LaserInk( s ).Opacity );
        Assert.Equal( TimeSpan.FromMilliseconds( LaserValues.DefaultFadeMs - 100 ), s.App.NextDelay( ) );
        s.Advance( LaserValues.DefaultFadeMs - 101 );
        Assert.Equal( 1, LaserInk( s ).Opacity );
        s.Advance( 1 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == LaserInkValues.Kind );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void ASolidLaserTrailNeverResumesFadingBeforeItGoes( )
    {
        var s = Scenario
            .Start( Scenario.StillToolbar( ) )
            .Command( CommandNames.ToggleLaserPointer )
            .Move( 300, 200 )
            .Move( 320, 210 )
            .Advance( 32 );

        Assert.True( LaserPointer( s ).TrailFades );

        s.App.ApplyConfiguration( Reduced( s.App.State.Config ) );
        Assert.False( LaserPointer( s ).TrailFades );
        RestoreMotion( s );
        Assert.False( LaserPointer( s ).TrailFades );
        Assert.NotEmpty( LaserPointer( s ).Trail );
        Assert.NotNull( s.App.NextDelay( ) );

        s.Advance( 118 );
        Assert.Empty( LaserPointer( s ).Trail );
        Assert.Null( s.App.NextDelay( ) );
        s.Move( 340, 220 );
        Assert.True( LaserPointer( s ).TrailFades );
    }

    private static PresentationVisual LaserPointer( Scenario s ) => Assert.Single(
        s.App.Build( ).Select( node => node.Payload ).OfType<PresentationVisual>( ), visual => visual.Kind == PresentationKind.Laser );
}
