using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A countdown for talks: a chip in a corner, kept apart from the session and exports, that wakes the app only while it runs and shows.</summary>
public sealed class PresenterTimerTests
{
    private static TimerVisual? Chip( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<TimerVisual>( )
        .SingleOrDefault( );

    private static Rect2 Bounds( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Payload is TimerVisual ).Bounds;

    /// <summary>Past what the start or a command animates, which wakes the app by itself.</summary>
    private static Scenario Settled( Scenario s )
    {
        for ( var step = 0; step < 300; step++ )
        {
            s.Advance( 100 );
        }

        return s;
    }

    private static void Click( Scenario s, string id )
    {
        var at = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:" + id ).Bounds.Center;

        s.Press( at.X, at.Y ).Release( );
    }

    [Fact]
    public void ItCountsDownThenTurnsAmberThenCountsUpInRed( )
    {
        var config = new AppConfig { Overlay = new( ) { TimerMinutes = 2 } };
        var s = Scenario.Start( config ).Command( CommandNames.TogglePresenterTimer );

        Assert.Equal( new TimerVisual( "02:00", TimerPhase.Counting ), Chip( s ) );

        s.Advance( 1000 );
        Assert.Equal( new TimerVisual( "01:59", TimerPhase.Counting ), Chip( s ) );

        s.Advance( 59000 );
        Assert.Equal( new TimerVisual( "01:00", TimerPhase.LastMinute ), Chip( s ) );

        s.Advance( 60000 );
        Assert.Equal( new TimerVisual( "+00:00", TimerPhase.Over ), Chip( s ) );

        s.Advance( 3661000 );
        Assert.Equal( new TimerVisual( "+1:01:01", TimerPhase.Over ), Chip( s ) );
    }

    [Fact]
    public void AClickPausesAndResumesAndResetStartsOverStopped( )
    {
        var s = Scenario.Start( ).Command( CommandNames.TogglePresenterTimer );
        var chip = Bounds( s ).Center;

        s.Advance( 10000 );
        s.Press( chip.X, chip.Y ).Release( );
        s.Advance( 300000 );
        Assert.Equal( "14:50", Chip( s )!.Label );

        s.Press( chip.X, chip.Y ).Release( );
        s.Advance( 10000 );
        Assert.Equal( "14:40", Chip( s )!.Label );

        s.Command( CommandNames.ResetPresenterTimer );
        s.Advance( 10000 );
        Assert.Equal( "15:00", Chip( s )!.Label );
    }

    [Fact]
    public void ItWakesTheAppOnlyWhileItRunsAndShows( )
    {
        var s = Settled( Scenario.Start( ) );
        Assert.Null( s.App.NextDelay( ) );

        s.Command( CommandNames.TogglePresenterTimer );
        Assert.InRange( s.App.NextDelay( ) ?? TimeSpan.Zero, TimeSpan.FromMilliseconds( 900 ), TimeSpan.FromSeconds( 1 ) );

        Settled( s.Command( CommandNames.PausePresenterTimer ) );
        Assert.Null( s.App.NextDelay( ) );

        Settled( s.Command( CommandNames.PausePresenterTimer ).Command( CommandNames.TogglePresenterTimer ) );
        Assert.Null( Chip( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    /// <summary>The owner loop asks again after waking: a deadline that moved by itself would never come due, and the chip would never repaint.</summary>
    [Fact]
    public void ItsDeadlineStaysDueUntilATickMovesItOn( )
    {
        var s = Settled( Scenario.Start( ) ).Command( CommandNames.TogglePresenterTimer );

        s.Wait( 1000 );

        Assert.Equal( TimeSpan.Zero, s.App.NextDelay( ) );

        s.Advance( 0 );

        Assert.Equal( "14:59", Chip( s )!.Label );
        Assert.InRange( s.App.NextDelay( ) ?? TimeSpan.Zero, TimeSpan.FromMilliseconds( 900 ), TimeSpan.FromSeconds( 1 ) );
    }

    [Fact]
    public void HidingLeavesItRunningAndAPageSwitchDoesNotTouchIt( )
    {
        var s = Scenario.Start( ).Command( CommandNames.ToggleWhiteboard ).Command( CommandNames.TogglePresenterTimer );

        s.Advance( 30000 );
        s.Command( CommandNames.TogglePresenterTimer );
        s.Advance( 30000 );
        s.Command( CommandNames.NewScene ).Command( CommandNames.TogglePresenterTimer );

        Assert.Equal( "14:00", Chip( s )!.Label );
    }

    [Fact]
    public void PresenterModeKeepsTheChipAndCanStartAndPauseIt( )
    {
        var config = new AppConfig { Overlay = new( ) { TimerStartsWithPresenter = true, TimerMinutes = 10 } };
        var s = Scenario.Start( config ).Command( CommandNames.TogglePresenterMode );

        Assert.Equal( "10:00", Chip( s )!.Label );
        s.Advance( 20000 );
        Assert.Equal( "09:40", Chip( s )!.Label );

        s.Command( CommandNames.TogglePresenterMode );
        s.Advance( 20000 );
        Assert.Equal( "09:40", Chip( s )!.Label );
    }

    [Fact]
    public void ThePlainPresenterModeLeavesTheTimerAlone( )
    {
        var s = Scenario.Start( ).Command( CommandNames.TogglePresenterMode );

        Assert.Null( Chip( s ) );
    }

    [Fact]
    public void TheFloatingBadgeKeepsClearOfTheChipInTheSameCorner( )
    {
        var config = new AppConfig { Overlay = new( ) { FloatingBadgePosition = BadgePosition.TopRight, FloatingBadgeAlways = true } };
        var s = Scenario.Start( config, size: new( 1920, 1080 ) ).Command( CommandNames.ToggleWhiteboard ).Command( CommandNames.TogglePresenterTimer );
        s.Advance( 16 );

        var nodes = s.App.Build( );
        var chip = nodes.Single( node => node.Payload is TimerVisual ).Bounds;
        var badge = nodes.First( node => node.Key.Owner.StartsWith( "board-badge", StringComparison.Ordinal ) ).Bounds;

        Assert.Null( chip.Intersect( badge ) );
    }

    [Fact]
    public void ItIsNoPartOfTheSessionOrItsHistory( )
    {
        var s = Scenario.Start( );
        var before = s.Session;

        s.Command( CommandNames.TogglePresenterTimer ).Command( CommandNames.ResetPresenterTimer );

        Assert.Same( before, s.Session );
    }

    [Fact]
    public void TheRightClickMenuSetsTheLengthAndCornerAndRemembersThem( )
    {
        var s = Scenario.Start( size: new( 1920, 1080 ) ).Command( CommandNames.TogglePresenterTimer );
        var home = Bounds( s );
        var chip = home.Center;

        s.Press( chip.X, chip.Y, button: MouseButton.Right ).Release( button: MouseButton.Right );
        Click( s, "chrome:timer-minutes:45" );
        s.Press( chip.X, chip.Y, button: MouseButton.Right ).Release( button: MouseButton.Right );
        Click( s, "chrome:timer-position:TopLeft" );

        Assert.Equal( 45, s.App.State.Config.Overlay.TimerMinutes );
        Assert.Equal( BadgePosition.TopLeft, s.App.State.Config.Overlay.TimerPosition );
        Assert.Contains( s.Effects, effect => effect is SaveConfiguration );
        Assert.Equal( "45:00", Chip( s )!.Label );
        Assert.True( Bounds( s ).Left < home.Left );
    }

    [Fact]
    public void ALengthOutOfRangeFallsBackToTheDefaults( )
    {
        var overlay = new AppConfig { Overlay = new( ) { TimerMinutes = 0, TimerPosition = ( BadgePosition ) 99 } }.Normalize( ).Overlay;

        Assert.Equal( PresenterTimerLimits.MinimumMinutes, overlay.TimerMinutes );
        Assert.Equal( BadgePosition.TopRight, overlay.TimerPosition );
    }
}
