using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The toolbar's menu sizes the toolbar with a slider that follows the pointer and stays under it, saving once when let go, and Ctrl
/// with the wheel over the toolbar does the same a notch at a time.
/// </summary>
public sealed class ToolbarSizeTests
{
    private const string SizeSlider = "toolbar-popup:chrome:toolbar-size";

    private const string Reset = "toolbar-popup:chrome:default-size";

    private const string Grip = TestNodeNames.ToolbarGrip;

    [Fact]
    public void DraggingTheSliderSizesTheToolbarLiveAndSavesOnceWhenLetGo( )
    {
        var s = OpenMenu( );
        var track = Track( s );

        s.Press( At( track, 0.4f ), track.Top );
        Assert.Equal( 1.5f, s.App.State.Toolbar.Scale );

        s.Move( At( track, 0.6f ), track.Top );
        var moved = s.App.State.Toolbar.Scale;
        Assert.Empty( s.Effects.OfType<SaveToolbar>( ) );

        s.Release( );

        Assert.Equal( moved, Assert.Single( s.Effects.OfType<SaveToolbar>( ) ).Config.Scale );
    }

    [Fact]
    public void TheSliderStaysUnderThePointerWhileTheToolbarGrows( )
    {
        var s = OpenMenu( );
        var track = Track( s );

        s.Press( At( track, 0.5f ), track.Top ).Move( At( track, 1 ), track.Top );

        Assert.Equal( ToolbarScaleLimits.Maximum, s.App.State.Toolbar.Scale );
        Assert.Equal( track, Track( s ) );
    }

    [Fact]
    public void TheMenuTakesTheNewSizeWhenItNextOpens( )
    {
        var s = OpenMenu( );
        var track = Track( s );

        s
            .Press( At( track, 1 ), track.Top )
            .Release( )
            .Key( TestKeys.Escape );

        Open( s );

        Assert.True( Track( s ).Width > track.Width, $"{Track( s )} after {track}" );
    }

    [Fact]
    public void LosingTheDragPutsTheSizeBackAndSavesNothing( )
    {
        var s = OpenMenu( );
        var track = Track( s );

        s.Press( At( track, 0.8f ), track.Top );
        s.Send( new InteractionCanceled( 1, "test" ) );

        Assert.Equal( 1, s.App.State.Toolbar.Scale );
        Assert.Empty( s.Effects.OfType<SaveToolbar>( ) );
    }

    [Fact]
    public void ReleasingOnTheSameSizeSavesNothing( )
    {
        var s = OpenMenu( );
        var track = Track( s );
        var same = At( track, (1 - ToolbarScaleLimits.Minimum) / (ToolbarScaleLimits.Maximum - ToolbarScaleLimits.Minimum) );

        s
            .Press( same, track.Top )
            .Release( );

        Assert.Empty( s.Effects.OfType<SaveToolbar>( ) );
    }

    [Fact]
    public void ResetIsOnlyOfferedAwayFromTheDefaultAndGoesBackToIt( )
    {
        Assert.False( Enabled( OpenMenu( ), Reset ) );

        var s = OpenMenu( 1.5f );
        Assert.True( Enabled( s, Reset ) );

        var button = Node( s, Reset ).Bounds.Center;

        s
            .Press( button.X, button.Y )
            .Release( );

        Assert.Equal( 1, s.App.State.Toolbar.Scale );
    }

    [Fact]
    public void CtrlAndTheWheelOverTheToolbarSizeItAndSayTheSize( )
    {
        var s = Start( );
        Point( s );

        s.Scroll( 2, Modifiers.Ctrl );

        Assert.Equal( 1.2f, s.App.State.Toolbar.Scale );
        Assert.Equal( 1.2f, s.Effects.OfType<SaveToolbar>( ).Last( ).Config.Scale );
        Assert.Equal( "Toolbar size 120%", s.App.State.Notices.Text );
    }

    [Fact]
    public void AtItsLimitTheWheelChangesAndSavesNothing( )
    {
        var s = Start( ToolbarScaleLimits.Maximum );
        Point( s );

        s.Scroll( 1, Modifiers.Ctrl );

        Assert.Empty( s.Effects.OfType<SaveToolbar>( ) );
    }

    [Fact]
    public void AWheelTurnShortOfANotchChangesNothing( )
    {
        var s = Start( );
        Point( s );

        s.Scroll( 0.25f, Modifiers.Ctrl );

        Assert.Equal( 1, s.App.State.Toolbar.Scale );
        Assert.Empty( s.Effects.OfType<SaveToolbar>( ) );
    }

    private static Scenario Start( float scale = ToolbarScaleLimits.Default ) => Scenario
        .Start( new AppConfig { Toolbar = new( ) { Scale = scale, IdleFade = false } }, size: new( 2400, 2000 ) );

    private static Scenario OpenMenu( float scale = ToolbarScaleLimits.Default ) => Open( Start( scale ) );

    private static Scenario Open( Scenario s )
    {
        var grip = Node( s, Grip ).Bounds.Center;

        return s
            .Press( grip.X, grip.Y, button: MouseButton.Right )
            .Release( button: MouseButton.Right );
    }

    private static void Point( Scenario s )
    {
        var grip = Node( s, Grip ).Bounds.Center;
        s.Move( grip.X, grip.Y );
    }

    /// <summary>The slider's track as drawn, with the menu at its default size.</summary>
    private static Rect2 Track( Scenario s ) => Slider.Track( Node( s, SizeSlider ).Bounds, inline: true );

    private static float At( Rect2 track, float share ) => track.Left + track.Width * share;

    private static DisplayNode Node( Scenario s, string owner ) => s
        .App.Build( )
        .Single( node => node.Key.Owner == owner );

    private static bool Enabled( Scenario s, string owner ) => Assert.IsType<WidgetVisual>( Node( s, owner ).Payload ).Enabled;
}
