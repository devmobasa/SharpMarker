using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>Wayscriber's laser ink: strokes dragged with the Laser hold, then fade as one group, and never touch the drawing.</summary>
public sealed class LaserInkTests
{
    [Fact]
    public void ADragLeavesInkThatHoldsThenFadesAndGoesWithoutTouchingTheDrawing( )
    {
        var s = Laser( );
        var history = s.Session.Histories[s.Scene.Id];
        Stroke( s, 300 );

        Assert.Empty( s.Scene.Shapes );
        Assert.Same( history, s.Session.Histories[s.Scene.Id] );
        Assert.Equal( 1, Ink( s )!.Opacity );

        // Once the pointer's short trail has gone, nothing needs a frame until the hold ends.
        s.Advance( 200 );
        Assert.Equal( 1, Ink( s )!.Opacity );
        Assert.Equal( TimeSpan.FromMilliseconds( LaserValues.DefaultHoldMs - 200 ), s.App.NextDelay( ) );

        s.Advance( LaserValues.DefaultHoldMs - 200 + LaserValues.DefaultFadeMs / 2 );
        Assert.InRange( Ink( s )!.Opacity, 0.4f, 0.6f );

        s.Advance( LaserValues.DefaultFadeMs );
        Assert.Null( Ink( s ) );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void AnotherStrokeBeforeTheFadeKeepsTheWholeGroup( )
    {
        var s = Laser( );
        Stroke( s, 300 );
        s.Advance( 1000 );
        Stroke( s, 400 );
        s.Advance( 1000 );

        var ink = Ink( s )!;
        Assert.Equal( 2, ink.Ink.Length );
        Assert.Equal( 1, ink.Opacity );
    }

    [Fact]
    public void TurningTheLaserOffTakesItsInk( )
    {
        var s = Laser( );
        Stroke( s, 300 );
        s.Command( CommandNames.ToggleLaserPointer );

        Assert.Null( Ink( s ) );
    }

    [Fact]
    public void ALostFocusEndsTheStrokeSoItsInkStillFades( )
    {
        var s = Laser( )
            .Press( 300, 300 )
            .Move( 320, 310 )
            .Move( 340, 320 );
        s.Send( new FocusChanged( s.App.State.Clock.Timestamp, true, true, false ) );
        s.Move( 400, 400 );

        Assert.Equal( 3, Ink( s )!.Ink.Single( ).Length );
        s.Advance( LaserValues.DefaultHoldMs + LaserValues.DefaultFadeMs + 100 );
        Assert.Null( Ink( s ) );
    }

    [Fact]
    public void ADragWithAButtonMappedToAToolDrawsNoLaserInk( )
    {
        var config = new AppConfig { Drawing = new( ) { DragTools = new( ) { Right = new( ) { DragTool = DragTool.Pen } } } };
        var s = Scenario
            .Start( Scenario.StillToolbar( config ) )
            .Command( CommandNames.ToggleLaserPointer )
            .Press( 300, 300, button: MouseButton.Right )
            .Move( 340, 320 )
            .Move( 380, 340 )
            .Release( button: MouseButton.Right )
            .Move( 420, 360 );

        Assert.Null( Ink( s ) );
    }

    [Fact]
    public void AReloadWhilePausedKeepsTheFadeOnTime( )
    {
        var s = Laser( );
        Stroke( s, 300 );
        s.Advance( 200 );
        s.Command( CommandNames.OpenCommandPalette );
        s.Advance( 10_000 );
        s.App.ApplyConfiguration( s.App.State.Config with { Overlay = s.App.State.Config.Overlay with { LaserWidth = 12 } } );
        s.Key( TestKeys.Escape );

        Assert.Equal( TimeSpan.FromMilliseconds( LaserValues.DefaultHoldMs - 200 ), s.App.NextDelay( ) );
    }

    [Fact]
    public void EscapeDuringAStrokeEndsItAsAGesture( )
    {
        var s = Laser( )
            .Press( 300, 300 )
            .Move( 320, 310 )
            .Key( TestKeys.Escape )
            .Move( 400, 400 );

        Assert.Equal( 2, Ink( s )!.Ink.Single( ).Length );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
    }

    [Fact]
    public void InkFromAStrokeDrawnWhilePassingThroughStaysForItsHold( )
    {
        var s = Scenario.Start( Scenario.StillToolbar( new AppConfig( ) ) );
        s.App.PassthroughSupported = true;
        s
            .Command( CommandNames.ToggleLaserPointer )
            .Command( CommandNames.TogglePassthrough )
            .Command( CommandNames.PassthroughDrawStroke );
        Stroke( s, 300 );

        Assert.True( s.App.PassingThrough );
        Assert.NotNull( Ink( s ) );
        s.Advance( LaserValues.DefaultHoldMs + LaserValues.DefaultFadeMs + 100 );
        Assert.Null( Ink( s ) );
    }

    [Fact]
    public void AStrokeStartedRightAfterAPauseKeepsTheInkThePauseHeld( )
    {
        var s = Laser( );
        Stroke( s, 300 );
        s.Advance( 200 );
        s.Command( CommandNames.OpenCommandPalette );
        var palette = s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( TestNodeNames.Palette, StringComparison.Ordinal ) ).Bounds.Center;

        // The pointer rests on the palette through the pause, and the next stroke starts where it is, without a move first.
        s.Move( palette.X, palette.Y );
        s.Advance( LaserValues.DefaultHoldMs + LaserValues.DefaultFadeMs + 500 );
        s
            .Key( TestKeys.Escape )
            .Press( palette.X, palette.Y );

        Assert.Equal( 2, Ink( s )!.Ink.Length );
    }

    [Fact]
    public void ANewStrokeAfterTheGroupHasFadedDoesNotBringItBack( )
    {
        var s = Laser( new( ) { LaserHoldMs = 0, LaserFadeMs = 0 } );
        Stroke( s, 300 );
        s.Press( 300, 400 );

        Assert.Single( Ink( s )!.Ink );
    }

    /// <summary>Strokes far apart are nodes of their own, so a change near one repaints only around it, not the screen between them.</summary>
    [Fact]
    public void EachStrokeIsANodeOverOnlyTheAreaItCovers( )
    {
        var s = Laser( );
        Stroke( s, 150 );
        s
            .Press( 1100, 650 )
            .Move( 1120, 660 )
            .Release( );

        var nodes = Nodes( s );
        Assert.Equal( 2, nodes.Length );
        Assert.NotEqual( nodes[0].Key, nodes[1].Key );
        Assert.All( nodes, node => Assert.True( node.Bounds.Width < 200 && node.Bounds.Height < 100, node.Bounds.ToString( ) ) );
    }

    [Fact]
    public void UnchangedInkIsTheSameVisualSoNothingRepaints( )
    {
        var s = Laser( );
        Stroke( s, 300 );

        Assert.Equal( Nodes( s ).Select( node => node.Payload ), Nodes( s ).Select( node => node.Payload ) );
    }

    [Fact]
    public void ClearCanvasTakesTheInkAtOnceAndKeepsTheLaser( )
    {
        var s = Laser( );
        Stroke( s, 300 );
        s.Command( CommandNames.ClearCanvas );

        Assert.Null( Ink( s ) );
        Assert.Equal( PresentationMode.Laser, s.App.PresentationMode );
    }

    [Fact]
    public void TheConfiguredColourAndWidthApplyToInkOnScreen( )
    {
        var s = Laser( );
        Stroke( s, 300 );
        s.App.ApplyConfiguration( s.App.State.Config with { Overlay = s.App.State.Config.Overlay with { LaserColor = "#00ff00", LaserWidth = 12 } } );

        var ink = Ink( s )!;
        Assert.Equal( new Rgba( 0, 255, 0 ), ink.InkColor );
        Assert.Equal( 12, ink.InkWidth );
    }

    [Fact]
    public void ANoFadeSettingRemovesTheInkAtTheEndOfTheHold( )
    {
        var s = Laser( new( ) { LaserHoldMs = 200, LaserFadeMs = 0 } );
        Stroke( s, 300 );

        s.Advance( 199 );
        Assert.NotNull( Ink( s ) );
        s.Advance( 1 );
        Assert.Null( Ink( s ) );
    }

    private static Scenario Laser( PresentationConfig? overlay = null ) => Scenario
        .Start( Scenario.StillToolbar( new AppConfig { Overlay = overlay ?? new( ) } ) )
        .Command( CommandNames.ToggleLaserPointer );

    private static void Stroke( Scenario s, float y )
    {
        s.Press( 300, y );
        for ( var step = 1; step <= 10; step++ )
        {
            s.Move( 300 + step * 10, y + step * 2 );
        }

        s.Release( );
    }

    /// <summary>The ink's nodes, one for each stroke.</summary>
    private static DisplayNode[] Nodes( Scenario s ) => [.. s.App.Build( ).Where( node => node.Key.Owner == LaserInkValues.Kind )];

    /// <summary>The group as one visual, its strokes in order; none without ink.</summary>
    private static PresentationVisual? Ink( Scenario s ) => Nodes( s )
            .Select( node => ( PresentationVisual ) node.Payload )
            .ToArray( ) is [var first, ..] strokes
        ? first with { Ink = [.. strokes.SelectMany( stroke => stroke.Ink )] }
        : null;
}
