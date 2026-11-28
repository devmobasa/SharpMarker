using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Each line draws itself along its path during its step, rather than appearing whole when the step ends.</summary>
public sealed class ReplayStrokeAnimationTests
{
    [Fact]
    public void AStrokeGrowsAcrossItsStep( )
    {
        var s = Scribbled( Scenario.StartCanvas( ) ).Command( CommandNames.ReplayDrawing );
        var whole = Assert.IsType<StrokeShape>( s.Scene.Shapes[0] ).Points.Length;

        s.Advance( 300 );

        Assert.InRange( GrownPoints( s ), whole / 2 - 1, whole / 2 + 1 );

        s.Advance( 150 );

        Assert.InRange( GrownPoints( s ), whole * 3 / 4 - 1, whole * 3 / 4 + 1 );

        s.Advance( 150 );

        Assert.Equal( whole, GrownPoints( s ) );
    }

    /// <summary>The owner loop polls the deadline, so it must stand still until it comes due, or a growing stroke would never repaint.</summary>
    [Fact]
    public void TheRepaintDeadlineComesDueWhileAStrokeGrows( )
    {
        var s = Scribbled( Scenario.StartCanvas( ) ).Command( CommandNames.ReplayDrawing );

        Assert.InRange( s.App.NextDelay( )!.Value.TotalMilliseconds, 1, 40 );

        s.Wait( 40 );

        Assert.Equal( TimeSpan.Zero, s.App.NextDelay( ) );
    }

    /// <summary>The desktop can ask for reduced motion while a replay plays: the stroke stops growing there and then.</summary>
    [Fact]
    public void ReducedMotionAtTheDesktopStopsAStrokeGrowing( )
    {
        var s = Scribbled( Scenario.StartCanvas( ) ).Command( CommandNames.ReplayDrawing );
        s.App.ApplyDesktopAppearance( light: false, accent: null, reducedMotion: true );

        s.Advance( 300 );

        Assert.Empty( Nodes( s ) );
    }

    /// <summary>A reload of the settings reaches an open replay as well.</summary>
    [Fact]
    public void AReloadReachesAnOpenReplay( )
    {
        var s = Scribbled( Scenario.StartCanvas( ) ).Command( CommandNames.ReplayDrawing );
        s.App.ApplyConfiguration( s.App.State.Config with { Drawing = s.App.State.Config.Drawing with { ReplayAnimateStrokes = false } } );

        s.Advance( 300 );

        Assert.Empty( Nodes( s ) );
    }

    /// <summary>A line's ends are measured from where it was placed, so half of a 200 pixel line ends at 100.</summary>
    [Fact]
    public void ALineGrowsToo( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.EnterLineMode );
        s.Press( 100, 100 ).Move( 300, 100 ).Release( );
        s.Command( CommandNames.ReplayDrawing ).Advance( 300 );

        Assert.Equal( 100, Assert.IsType<LineShape>( Grown( s ) ).End.X, 0 );
    }

    /// <summary>A rectangle has no path to follow; it appears as its step ends, and asks for no repaint until then.</summary>
    [Fact]
    public void AShapeWithNoPathAppearsWhenItsStepEnds( )
    {
        var s = Scenario.StartCanvas( ).Command( CommandNames.EnterRectangleMode );
        s.Press( 100, 100 ).Move( 300, 200 ).Release( );
        s.Command( CommandNames.ReplayDrawing );

        Assert.Equal( 600, s.App.NextDelay( )!.Value.TotalMilliseconds, 0 );

        s.Advance( 300 );

        Assert.Empty( Nodes( s ) );

        s.Advance( 300 );

        Assert.Single( Nodes( s ) );
    }

    /// <summary>Paused, the place shown is a step, so nothing is left half drawn.</summary>
    [Fact]
    public void PausingShowsAWholeFrame( )
    {
        var s = Scribbled( Scenario.StartCanvas( ) ).Command( CommandNames.ReplayDrawing ).Advance( 300 );

        s.Key( TestKeys.Space );

        Assert.Empty( Nodes( s ) );
    }

    /// <summary>Reduced motion keeps the screen still, and a saved file keeps the option: nothing moves until it is played.</summary>
    [Fact]
    public void ReducedMotionTurnsItOffOnScreenOnly( )
    {
        var config = new AppConfig { Ui = new( ) { ReducedMotion = ReducedMotion.On } };
        var s = Scribbled( Scenario.StartCanvas( config ) ).Command( CommandNames.ReplayDrawing ).Advance( 300 );

        Assert.Empty( Nodes( s ) );

        s.Command( CommandNames.ExportReplayGif ).Key( TestKeys.Enter );

        Assert.True( Assert.Single( s.Effects.OfType<SaveReplay>( ) ).Options.AnimateStrokes );
    }

    [Fact]
    public void TheOptionTurnsItOffAndIsKept( )
    {
        var s = Scribbled( Scenario.StartCanvas( ) ).Command( CommandNames.ReplayDrawing );

        Click( s, "…" );
        Click( s, "Animate strokes" );
        s.Advance( 300 );

        Assert.Empty( Nodes( s ) );
        Assert.False( s.Effects.OfType<SaveConfiguration>( ).Last( ).Config.Drawing.ReplayAnimateStrokes );
    }

    /// <summary>A stroke, as the pen leaves it, with a good many points.</summary>
    private static Scenario Scribbled( Scenario s )
    {
        s.Press( 100, 100 );
        for ( var index = 1; index <= 40; index++ )
        {
            s.Move( 100 + index * 8, 100 + index % 5 * 8 );
        }

        return s.Release( );
    }

    private static int GrownPoints( Scenario s ) => Assert.IsType<StrokeShape>( Grown( s ) ).Points.Length;

    private static object? Grown( Scenario s ) => Assert.Single( Nodes( s ) ).Payload;

    private static IEnumerable<DisplayNode> Nodes( Scenario s )
    {
        var document = s
            .App.Build( )
            .Select( node => node.Payload )
            .OfType<DocumentVisual>( )
            .SingleOrDefault( );

        return document is null ? [] : document.Nodes;
    }

    private static void Click( Scenario s, string label )
    {
        var center = s
            .App.Build( )
            .Last( node => node.Payload is WidgetVisual visual && visual.Label == label ).Bounds.Center;

        s.Press( center.X, center.Y ).Release( );
    }
}
