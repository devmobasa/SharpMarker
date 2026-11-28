using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// The tool preview bubble beside the pointer, Wayscriber's <c>show_tool_preview</c>: off by default, then the current tool's icon and a
/// dot in its colour at its width, 16 px below and right of a pointer resting on the canvas.
/// </summary>
[Collection( typeof( ToolPreviewBudgetCollection ) )]
public sealed class ToolPreviewTests( ITestOutputHelper output )
{
    private const string Owner = "tool-preview";

    private const int MeasurementSamples = 5;

    private const int WarmupFrames = 200;

    [Fact]
    public void ThePreviewIsOffByDefault( )
    {
        var s = Scenario
            .Start( )
            .Move( 300, 200 );

        Assert.Null( Preview( s ) );
    }

    [Fact]
    public void ThePreviewShowsThePensIconColourAndWidthBesideThePointer( )
    {
        var s = Hovering( 300, 200 );

        var node = Assert.Single( s
            .App.Build( )
            .Where( item => item.Key.Owner == Owner ) );

        var visual = Assert.IsType<ToolPreviewVisual>( node.Payload );
        var pen = s.Session.Tools.StyleFor( Tool.Pen );
        Assert.Equal( NodeLayer.Presentation, node.Key.Layer );
        Assert.Equal( CommandIds.ToolPen, visual.Icon );
        Assert.Equal( pen.Stroke, visual.Color );
        Assert.Equal( pen.Width, visual.DotDiameter );
        Assert.False( visual.Neutral );
        Assert.Equal( new Rect2( 316, 216, 316 + 12 + 4 + pen.Width + 12, 216 + 12 + 12 ), node.Bounds );
    }

    [Fact]
    public void TheDotFollowsTheToolAndItsWidthWithinThreeToFourteenPixels( )
    {
        var s = Hovering( 300, 200 );

        s
            .Command( CommandNames.SetDrawingThickness, 40f )
            .Move( 301, 200 );

        Assert.Equal( 14, Preview( s )!.DotDiameter );

        s
            .Command( CommandNames.EnterSelectMode )
            .Move( 302, 200 );

        Assert.Equal( CommandIds.ToolSelect, Preview( s )!.Icon );
        Assert.True( Preview( s )!.Neutral );

        s
            .Command( CommandNames.EnterObjectEraserMode )
            .Move( 303, 200 );

        Assert.Equal( CommandIds.ToolEraser, Preview( s )!.Icon );
        Assert.True( Preview( s )!.Neutral );
    }

    [Fact]
    public void ThePreviewStaysInsideTheOutputNearItsEdge( )
    {
        var s = Hovering( 795, 595 );

        var bounds = s
            .App.Build( )
            .Single( node => node.Key.Owner == Owner ).Bounds;

        Assert.Equal( 796, bounds.Right, 3 );
        Assert.Equal( 596, bounds.Bottom, 3 );
    }

    [Fact]
    public void ThePreviewHidesWhileAStrokeIsDrawnAndComesBackAfterIt( )
    {
        var s = Hovering( 300, 200 );

        s
            .Press( 300, 200 )
            .Move( 340, 220 );

        Assert.Null( Preview( s ) );

        s
            .Release( )
            .Move( 350, 230 );

        Assert.NotNull( Preview( s ) );
    }

    [Fact]
    public void ThePreviewHidesOverTheToolbarInPresenterModeAndWithTheLaser( )
    {
        var s = Hovering( 300, 300 );
        var toolbar = s
            .App.Build( )
            .First( node => node.Key.Owner == "toolbar:" + CommandIds.ToolPen ).Bounds.Center;

        s.Move( toolbar.X, toolbar.Y );
        Assert.Null( Preview( s ) );

        s
            .Move( 300, 300 )
            .Command( CommandNames.ToggleLaserPointer )
            .Move( 301, 300 );

        Assert.Null( Preview( s ) );

        s
            .Command( CommandNames.ToggleLaserPointer )
            .Command( CommandNames.TogglePresenterMode )
            .Move( 302, 300 );

        Assert.Null( Preview( s ) );
    }

    [Fact]
    public void AReloadTurnsThePreviewOnAndOff( )
    {
        var s = Scenario
            .Start( )
            .Move( 300, 200 );

        s.App.ApplyConfiguration( new AppConfig { Toolbar = new ToolbarConfig { ShowToolPreview = true } } );
        Assert.NotNull( Preview( s ) );

        s.App.ApplyConfiguration( new AppConfig( ) );
        Assert.Null( Preview( s ) );
    }

    [Theory]
    [InlineData( true, true )]
    [InlineData( false, true )]
    [InlineData( true, false )]
    [InlineData( false, false )]
    public void PresenterHidingReloadsWithoutChangingThePreviewPreference( bool hide, bool enabled )
    {
        var s = Hovering( 300, 200 );
        var config = s.App.State.Config with { Toolbar = s.App.State.Config.Toolbar with { ShowToolPreview = enabled } };
        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { PresenterHideToolPreview = hide } } );
        s.Command( CommandNames.TogglePresenterMode );

        Assert.Equal( enabled && !hide, Preview( s ) is not null );
        Assert.Equal( enabled, s.App.State.Toolbar.ShowToolPreview );

        s.App.ApplyConfiguration( config with { Overlay = config.Overlay with { PresenterHideToolPreview = !hide } } );
        Assert.Equal( enabled && hide, Preview( s ) is not null );

        s.Command( CommandNames.TogglePresenterMode );
        Assert.Equal( enabled, Preview( s ) is not null );
        Assert.Equal( enabled, s.App.State.Toolbar.ShowToolPreview );

        s.Command( CommandNames.ToggleFocusMode );
        Assert.Null( Preview( s ) );
    }

    /// <summary>
    /// A frame of a resting pointer reuses the preview's node and visual, so it allocates no more than a frame without the preview but for the
    /// list's slot; a motion makes one small node for the new place, never more.
    /// </summary>
    [Fact]
    public void FramesOfARestingPointerAllocateNothingForThePreviewAndMotionsLittle( )
    {
        var frames = (Without: Measure( false, moving: false ), With: Measure( true, moving: false ));
        var motions = (Without: Measure( false, moving: true ), With: Measure( true, moving: true ));
        output.WriteLine( $"100 frames: {frames.Without} / {frames.With} bytes; 100 motions and frames: {motions.Without} / {motions.With} bytes" );

        // The display list's array has one slot more for the node, eight bytes a frame.
        Assert.True( frames.With <= frames.Without + 1_024, $"{frames.With} bytes with the preview, {frames.Without} without" );
        Assert.True( motions.With <= motions.Without + 32_768, $"{motions.With} bytes with the preview, {motions.Without} without" );
    }

    private static long Measure( bool preview, bool moving )
    {
        var s = Scenario.Start( new AppConfig { Toolbar = new ToolbarConfig { ShowToolPreview = preview, IdleFade = false } } );
        for ( var index = 0; index < WarmupFrames; index++ )
        {
            s.Move( 300 + index, 200 );
            s.App.Build( );
        }

        // As in the rendering allocation probes, a bounded minimum removes intermittent runner overhead, not recurring frame allocations.
        var minimum = long.MaxValue;
        for ( var sample = 0; sample < MeasurementSamples; sample++ )
        {
            var before = GC.GetAllocatedBytesForCurrentThread( );
            for ( var index = 0; index < 100; index++ )
            {
                Step( s, index, moving );
            }

            minimum = Math.Min( minimum, GC.GetAllocatedBytesForCurrentThread( ) - before );
        }

        return minimum;
    }

    private static void Step( Scenario s, int index, bool moving )
    {
        if ( moving )
        {
            s.Move( 300, 200 + index % 2 );
        }

        s.App.Build( );
    }

    private static Scenario Hovering( float x, float y ) => Scenario
        .Start( new AppConfig { Toolbar = new ToolbarConfig { ShowToolPreview = true } } )
        .Move( x, y );

    private static ToolPreviewVisual? Preview( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<ToolPreviewVisual>( )
        .SingleOrDefault( );
}
