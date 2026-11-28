using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>The options under the replay bar's More button, which are settings: they apply at once, are kept, and reach the saved file.</summary>
public sealed class ReplayOptionsTests
{
    /// <summary>Without strokes that grow, a step shows whole at its deadline, which is what these count.</summary>
    private static readonly AppConfig Unanimated = new( ) { Drawing = new( ) { ReplayAnimateStrokes = false } };

    private const int OneMinute = 60_000;

    [Fact]
    public void MoreShowsEachOptionWithItsValue( )
    {
        var s = Drawn( 2 ).Command( CommandNames.ReplayDrawing );

        Click( s, "…" );

        Assert.NotNull( Button( s, "Pacing: Even steps" ) );
        Assert.NotNull( Button( s, "Hold first frame: 0 s" ) );
        Assert.NotNull( Button( s, "Hold last frame: 2 s" ) );
        Assert.NotNull( Button( s, "Video size: Automatic" ) );
        Assert.NotNull( Button( s, "Live page background: White" ) );
        Assert.NotNull( Button( s, "Replay settings…" ) );
    }

    /// <summary>A choice is a setting: it saves the configuration, and the next saved replay carries it.</summary>
    [Fact]
    public void AnOptionIsKeptInTheConfigurationAndReachesTheFile( )
    {
        var s = Drawn( 2 ).Command( CommandNames.ExportReplayGif );

        Choose( s, "Hold last frame: 2 s", "5 s" );
        Choose( s, "Hold first frame: 0 s", "1 s" );
        Choose( s, "Video size: Automatic", "720p" );
        Choose( s, "Live page background: White", "Transparent (GIF only)" );
        s.Key( TestKeys.Enter );

        var saved = Assert.Single( s.Effects.OfType<SaveReplay>( ) );
        Assert.Equal( new ReplayFileOptions( 1, 5, ReplaySize.P720, ReplayLivePage.Transparent ), saved.Options );
        Assert.Equal( ReplaySize.P720, s.Effects.OfType<SaveConfiguration>( ).Last( ).Config.Drawing.ReplaySize );
    }

    /// <summary>Real timing plays each step for as long as it took, a long gap shortened to two seconds and a quick one kept to a tenth.</summary>
    [Fact]
    public void RealTimingFollowsTheDrawingAndShortensLongGaps( )
    {
        var s = Drawn( 2 ).Advance( 500 );
        Draw( s, 1 );
        s.Advance( 10 * OneMinute );
        Draw( s, 1 );
        s.Command( CommandNames.ExportReplayGif );

        Choose( s, "Pacing: Even steps", "Real timing" );
        s.Key( TestKeys.Enter );

        var steps = Assert.Single( s.Effects.OfType<SaveReplay>( ) ).StepMilliseconds;
        Assert.Equal( 600, steps[0] );
        Assert.Equal( 100, steps[1] );
        Assert.Equal( 500, steps[2] );
        Assert.Equal( 2000, steps[3] );
    }

    /// <summary>A speed applies on top of real timing, and a fit keeps its proportions.</summary>
    [Fact]
    public void AFitKeepsTheProportionsOfRealTiming( )
    {
        var config = new AppConfig { Drawing = new( ) { ReplayPacing = ReplayPacing.RealTiming, ReplayAnimateStrokes = false } };
        var s = Scenario.StartCanvas( config );
        Draw( s, 1 );
        s.Advance( 1000 );
        Draw( s, 1 );
        s.Advance( 2000 );
        Draw( s, 1 );
        s.Command( CommandNames.ExportReplayGif );

        Click( s, "1×" );
        Click( s, "Fit to 30 s" );
        s.Key( TestKeys.Enter );

        var steps = Assert.Single( s.Effects.OfType<SaveReplay>( ) ).StepMilliseconds;
        Assert.InRange( steps.Sum( ), 29_900, 30_100 );
        Assert.True( steps[2] > steps[1], $"{steps[1]} {steps[2]}" );
    }

    /// <summary>Real timing paces the player on screen too, from the step shown.</summary>
    [Fact]
    public void RealTimingPacesThePlayer( )
    {
        var config = new AppConfig { Drawing = new( ) { ReplayPacing = ReplayPacing.RealTiming, ReplayAnimateStrokes = false } };
        var s = Scenario.StartCanvas( config );
        Draw( s, 2 );
        s.Advance( 1500 );
        Draw( s, 1 );
        s.Command( CommandNames.ReplayDrawing ).Advance( 600 );

        Assert.Equal( 1, Shown( s ) );
        s.Advance( 100 );
        Assert.Equal( 2, Shown( s ) );
        s.Advance( 1400 );
        Assert.Equal( 2, Shown( s ) );
        s.Advance( 200 );
        Assert.Equal( 3, Shown( s ) );
    }

    [Fact]
    public void TheRangesCountWhatTheSettingsSay( )
    {
        var config = new AppConfig { Drawing = new( ) { ReplayLastSteps = 3, ReplayLastMinutes = 1, ReplayAnimateStrokes = false } };
        var s = Scenario.StartCanvas( config );
        Draw( s, 2 );
        s.Advance( 2 * OneMinute );
        Draw( s, 4 );
        s.Command( CommandNames.ReplayDrawing );

        Click( s, "Everything" );
        Click( s, "Last 3 steps" );

        Assert.Equal( 3, Shown( s ) );

        Click( s, "Last 3 steps" );
        Click( s, "Last 1 minutes" );

        Assert.Equal( 2, Shown( s ) );
    }

    private static Scenario Drawn( int strokes )
    {
        var s = Scenario.StartCanvas( Unanimated );
        Draw( s, strokes );

        return s;
    }

    private static void Draw( Scenario s, int strokes )
    {
        for ( var index = 0; index < strokes; index++ )
        {
            var y = 120 + index * 8;
            s.Press( 100, y ).Move( 300, y ).Release( );
        }
    }

    private static void Choose( Scenario s, string row, string choice )
    {
        Click( s, "…" );
        Click( s, row );
        Click( s, choice );
    }

    private static int Shown( Scenario s ) => s
                                                  .App.Build( )
                                                  .Select( node => node.Payload )
                                                  .OfType<DocumentVisual>( )
                                                  .SingleOrDefault( )
                                                  ?.Nodes.Length ??
                                              0;

    /// <summary>The bar names the count in the settings, so a reload that changes it changes what plays. A range dragged by hand stays.</summary>
    [Fact]
    public void AReloadCountsARangeAgainAndLeavesACustomOne( )
    {
        var s = Scenario.StartCanvas( new AppConfig { Drawing = new( ) { ReplayLastSteps = 5, ReplayAnimateStrokes = false } } );
        Draw( s, 8 );
        s.Command( CommandNames.ExportReplayGif );
        Click( s, "Everything" );
        Click( s, "Last 5 steps" );

        s.App.ApplyConfiguration( s.App.State.Config with { Drawing = s.App.State.Config.Drawing with { ReplayLastSteps = 3 } } );

        Assert.NotNull( Button( s, "Last 3 steps" ) );
        Assert.NotNull( Button( s, "3 of 8 steps · 2 s" ) );

        var line = Bar( s );
        s.Press( line.Left + line.Width * 5 / 8, line.Center.Y ).Move( line.Left + line.Width * 6 / 8, line.Center.Y ).Release( );
        s.App.ApplyConfiguration( s.App.State.Config with { Drawing = s.App.State.Config.Drawing with { ReplayLastSteps = 4 } } );

        Assert.NotNull( Button( s, "Custom" ) );
        Assert.NotNull( Button( s, "2 of 8 steps · 2 s" ) );
    }

    private static Rect2 Bar( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Payload is ReplayTimelineVisual ).Bounds;

    /// <summary>On a short output a menu scrolls under the wheel, while the view behind it stays where it is.</summary>
    [Theory]
    [InlineData( 1f )]
    [InlineData( 0.5f )]
    [InlineData( 2f )]
    public void TheWheelScrollsAMenuAndLeavesTheView( float scale )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new( ) { Scale = scale } }, size: new( 800, 240 ) );
        s.Press( 300, 120 ).Move( 500, 130 ).Release( );
        s.Command( CommandNames.ExportReplayGif );
        Click( s, "…" );
        var view = s.App.State.Viewport;
        var row = Button( s, "Pacing: Even steps" )!.Value;

        s.Move( row.Center.X, row.Center.Y ).Scroll( -3 );

        Assert.NotEqual( row, Button( s, "Pacing: Even steps" ) );
        Assert.Equal( view, s.App.State.Viewport );

        s.Move( 20, 20 ).Scroll( -3 );

        Assert.Equal( view, s.App.State.Viewport );
    }

    private static Rect2? Button( Scenario s, string label ) => s
        .App.Build( )
        .Where( node => node.Payload is WidgetVisual visual && visual.Label == label )
        .Select( node => ( Rect2? ) node.Bounds )
        .LastOrDefault( );

    private static void Click( Scenario s, string label )
    {
        var button = Button( s, label );
        Assert.NotNull( button );
        var center = button.Value.Center;
        s.Press( center.X, center.Y ).Release( );
    }
}
