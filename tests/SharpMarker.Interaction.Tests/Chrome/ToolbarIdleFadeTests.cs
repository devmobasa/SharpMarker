using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.TestSupport;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The toolbar's idle fade, as Wayscriber's: four seconds after the overlay shows or a stroke last began or ended, it dims to 55% over
/// 300 ms, and it comes back over 150 ms when the pointer reaches it or a stroke begins. Its menus, the keyboard on it and the Restore
/// button keep it at full strength, and Dim when idle turns it off.
/// </summary>
public sealed class ToolbarIdleFadeTests
{
    private const float Dimmed = 0.55f;

    [Fact]
    public void TheToolbarDimsFourSecondsAfterTheOverlayShowsAndComesBackUnderThePointer( )
    {
        var s = Start( )
            .Advance( 3990 );

        Assert.Equal( 1, Opacity( s ) );

        // Halfway through the 300 ms, easing out: 1 - 0.45 × (1 - 0.5³).
        s
            .Advance( 10 )
            .Advance( 150 );

        Assert.Equal( 0.60625f, Opacity( s ), 0.002f );
        s.Advance( 150 );
        Assert.All( ToolbarNodes( s ), node => Assert.Equal( Dimmed, node.Opacity ) );
        Assert.NotEmpty( ToolbarNodes( s ) );

        var select = Center( s, "toolbar:tool.select" );

        // It comes back over 150 ms: halfway, 0.55 + 0.45 × (1 - 0.5³).
        s
            .Move( select.X, select.Y )
            .Advance( 0 )
            .Advance( 75 );

        Assert.Equal( 0.94375f, Opacity( s ), 0.002f );
        s.Advance( 75 );
        Assert.All( ToolbarNodes( s ), node => Assert.Equal( 1, node.Opacity ) );

        // The gap between two islands is the toolbar too: crossing it does not dim it.
        var islands = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) && node.Key.Owner.EndsWith( ":panel", StringComparison.Ordinal ) )
            .Select( node => node.Bounds )
            .OrderBy( bounds => bounds.Left )
            .ToArray( );

        s
            .Move( (islands[0].Right + islands[1].Left) / 2, islands[0].Center.Y )
            .Advance( 0 )
            .Advance( 300 );

        Assert.Equal( 1, Opacity( s ) );

        // A dimmed toolbar still takes clicks.
        s
            .Move( 900, 600 )
            .Advance( 0 )
            .Advance( 300 );

        Assert.Equal( Dimmed, Opacity( s ) );
        s
            .Press( select.X, select.Y )
            .Release( );

        Assert.Equal( Tool.Select, s.App.State.Session.Tools.CurrentTool );
    }

    [Fact]
    public void AStrokeBringsItBackAndTheFourSecondsStartAgainWhenTheStrokeEnds( )
    {
        var s = Start( )
            .Advance( 4000 )
            .Advance( 300 );

        Assert.Equal( Dimmed, Opacity( s ) );

        // The owner loop ticks at once when the fade has somewhere new to go.
        s.Press( 300, 400 );
        Assert.Equal( TimeSpan.Zero, s.App.NextDelay( ) );
        s
            .Advance( 0 )
            .Advance( 150 );

        Assert.Equal( 1, Opacity( s ) );

        s
            .Move( 360, 440 )
            .Advance( 3000 )
            .Release( )
            .Advance( 3990 );

        Assert.Equal( 1, Opacity( s ) );
        s
            .Advance( 10 )
            .Advance( 300 );

        Assert.Equal( Dimmed, Opacity( s ) );
        Assert.Single( s.Scene.Shapes );
    }

    [Fact]
    public void ItsMenusTheKeyboardAndTheRestoreButtonKeepItAtFullStrength( )
    {
        var menu = Start( );
        menu.App.OpenToolbarMenu( TokenNames.Settings, new( 900, 50, 940, 84 ) );
        menu
            .Advance( 5000 )
            .Advance( 300 );

        Assert.Equal( 1, Opacity( menu ) );
        menu
            .Press( 300, 600 )
            .Release( )
            .Advance( 0 )
            .Advance( 300 );

        Assert.DoesNotContain( TestSurfaceNames.ToolbarPopup, menu.Surfaces );
        Assert.Equal( Dimmed, Opacity( menu ) );

        var keyboard = Start( )
            .Command( CommandNames.FocusToolbar )
            .Advance( 5000 )
            .Advance( 300 );

        Assert.Equal( 1, Opacity( keyboard ) );

        var micro = Start( new AppConfig { Toolbar = new( ) { Display = ToolbarDisplay.Micro } } )
            .Advance( 5000 )
            .Advance( 300 );

        Assert.Equal( 1, micro
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:recover" )
            .Opacity );
    }

    [Fact]
    public void DimWhenIdleTurnsOffInTheSettingsMenuAndIsSaved( )
    {
        var s = Start( );
        s.App.OpenToolbarMenu( TokenNames.Settings, new( 900, 50, 940, 84 ) );
        var fade = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar-popup:fade" );

        Assert.Equal( "Dim when idle", Assert.IsType<WidgetVisual>( fade.Payload )
            .Label );

        Assert.True( Assert.IsType<WidgetVisual>( fade.Payload )
            .Checked );

        s
            .Press( fade.Bounds.Center.X, fade.Bounds.Center.Y )
            .Release( );

        Assert.False( s.App.State.Toolbar.IdleFade );
        Assert.Contains( s.Effects, effect => effect is SaveToolbar { Config.IdleFade: false } );
        s
            .Press( 300, 600 )
            .Release( )
            .Advance( 5000 )
            .Advance( 300 );

        Assert.Equal( 1, Opacity( s ) );
    }

    [Fact]
    public void ShowingTheOverlayAgainBringsItBackAtOnceAndTheFourSecondsStartAgain( )
    {
        var s = Start( )
            .Advance( 4000 )
            .Advance( 300 );

        Assert.Equal( Dimmed, Opacity( s ) );

        s
            .Send( new FocusChanged( s.App.State.Clock.Timestamp, true, false, false ) )
            .Wait( 60000 )
            .Send( new FocusChanged( s.App.State.Clock.Timestamp, true, false, true ) );

        Assert.Equal( 1, Opacity( s ) );
        s.Advance( 3990 );
        Assert.Equal( 1, Opacity( s ) );
        s
            .Advance( 10 )
            .Advance( 300 );

        Assert.Equal( Dimmed, Opacity( s ) );
    }

    /// <summary>
    /// The owner loop sends a tick only once a deadline is due, so the idle time and each frame of the fade must stay due until a tick
    /// takes them, and the loop goes idle once the toolbar has dimmed.
    /// </summary>
    [Fact]
    public void TheFadeWakesTheOwnerLoopWithoutInputUntilItHasDimmed( )
    {
        var s = Start( );
        Assert.Equal( TimeSpan.FromSeconds( 4 ), s.App.NextDelay( ) );

        var ticks = 0;
        while ( s.App.NextDelay( ) is { } delay && ticks < 100 )
        {
            if ( delay > TimeSpan.Zero )
            {
                s.Wait( ( int ) Math.Ceiling( delay.TotalMilliseconds ) );
                Assert.Equal( TimeSpan.Zero, s.App.NextDelay( ) );
            }

            s.Advance( 0 );
            ticks++;
        }

        Assert.Equal( Dimmed, Opacity( s ) );
        Assert.InRange( ticks, 18, 22 );
    }

    /// <summary>A freeform polygon finished with Enter long after its last point is a stroke ending, which brings the toolbar back.</summary>
    [Fact]
    public void AFreeformPolygonFinishedWithEnterBringsItBack( )
    {
        var s = Start( )
            .Command( CommandNames.EnterFreeformPolygonMode );

        foreach ( var (x, y) in new[] { (300f, 400f), (500f, 400f), (400f, 550f) } )
        {
            s
                .Press( x, y )
                .Release( );
        }

        s
            .Advance( 4000 )
            .Advance( 300 );

        Assert.Equal( Dimmed, Opacity( s ) );

        s
            .Key( TestKeys.Enter )
            .Advance( 0 )
            .Advance( 150 );

        Assert.Single( s.Scene.Shapes );
        Assert.Equal( 1, Opacity( s ) );
    }

    /// <summary>
    /// A finger that taps the toolbar and lifts with no mouse on the overlay, or a pointer device that goes while on the toolbar, leaves
    /// nothing over it to hold it.
    /// </summary>
    [Fact]
    public void APointerThatLeftTheOverlayDoesNotHoldIt( )
    {
        var tapped = Start( );
        var select = Center( tapped, "toolbar:tool.select" );
        tapped
            .Press( select.X, select.Y )
            .Release( )
            .Advance( 5000 )
            .Advance( 300 );

        Assert.Equal( 1, Opacity( tapped ) );
        tapped
            .Send( new PointerLeft( tapped.App.State.Clock.Timestamp ) )
            .Advance( 0 )
            .Advance( 300 );

        Assert.Equal( Dimmed, Opacity( tapped ) );

        var removed = Start( )
            .Move( select.X, select.Y )
            .Advance( 5000 )
            .Advance( 300 );

        Assert.Equal( 1, Opacity( removed ) );
        removed
            .Send( new FocusChanged( removed.App.State.Clock.Timestamp, false, true, false ) )
            .Advance( 0 )
            .Advance( 300 );

        Assert.Equal( Dimmed, Opacity( removed ) );
    }

    [Fact]
    public void ReachingTheGapBetweenIslandsFromTheCanvasAsksForTheFrameThatBringsTheToolbarBack( )
    {
        var s = Start( )
            .Advance( 4000 )
            .Advance( 300 )
            .Move( 900, 600 );

        Assert.Equal( Dimmed, Opacity( s ) );
        var islands = s
            .App.Build( )
            .Where( node => node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) && node.Key.Owner.EndsWith( ":panel", StringComparison.Ordinal ) )
            .Select( node => node.Bounds )
            .OrderBy( bounds => bounds.Left )
            .ToArray( );

        var gap = new PointerMoved( 0, new( (islands[0].Right + islands[1].Left) / 2, islands[0].Center.Y ), PointerButtons.None, Modifiers.None );
        Assert.True( s.App.Handle( gap ).RequestsFrame );
        s.App.Build( );
        Assert.False( s.App.Handle( gap with { Position = gap.Position + new Vector2( 0, 1 ) } ).RequestsFrame );
    }

    private static Scenario Start( AppConfig? config = null ) => Scenario
        .Start( config, size: new( 1920, 1080 ) )
        .Move( 900, 600 );

    private static float Opacity( Scenario s ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == TestNodeNames.ToolbarPen ).Opacity;

    private static DisplayNode[] ToolbarNodes( Scenario s ) =>
    [
        .. s
            .App.Build( )
            .Where( node => node.Key.Layer == NodeLayer.Chrome && node.Key.Owner.StartsWith( "toolbar:", StringComparison.Ordinal ) )
    ];

    private static Point2 Center( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner ).Bounds.Center;
}
