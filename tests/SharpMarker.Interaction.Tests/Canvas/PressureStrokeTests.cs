using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PressureStrokeTests
{
    [Theory]
    [InlineData( 5, 0, .05f )]
    [InlineData( 25, 0, .25f )]
    [InlineData( 25, .5f, .625f )]
    [InlineData( 25, 1, 1 )]
    [InlineData( 100, .3f, 1 )]
    public void ATapUsesPressPressureAsAFractionOfTheChosenWidth( int minimum, float pressure, float expected )
    {
        var app = Create( minimum );
        Press( app, pressure );
        Release( app, 100 );
        var stroke = Stroke( app );

        Assert.Single( stroke.Points );
        Assert.Equal( expected, Assert.Single( stroke.Pressure!.Value ), 5 );
        Assert.Equal( 6, stroke.Style.Width );
    }

    [Theory]
    [InlineData( Tool.Pen, true, true, true )]
    [InlineData( Tool.ShapePen, true, true, true )]
    [InlineData( Tool.Highlighter, true, true, false )]
    [InlineData( Tool.Pen, false, true, false )]
    [InlineData( Tool.Pen, true, false, false )]
    public void OnlyAnEnabledPenStrokeThatStartsWithPressureCapturesIt( Tool tool, bool enabled, bool hasPressure, bool expected )
    {
        var app = Create( );
        app.ApplyConfiguration( app.State.Config with { Tablet = app.State.Config.Tablet with { Pressure = enabled } } );
        app.Execute( tool switch
        {
            Tool.ShapePen => CommandNames.ToggleShapePen,
            Tool.Highlighter => CommandNames.EnterHighlighterMode,
            _ => CommandNames.EnterPenMode
        } );

        Press( app, hasPressure ? .5f : null );
        Sample( app, 120, .8f );
        Release( app, 120 );
        if ( tool == Tool.ShapePen )
        {
            app.Execute( CommandNames.Undo );
        }

        Assert.Equal( expected, Stroke( app ).Pressure is not null );
    }

    [Fact]
    public void SettingsAreSnapshottedAndAllFullWidthSamplesSurviveSmoothing( )
    {
        var app = Create( );
        Press( app, 1 );
        app.Execute( CommandNames.SetDrawingThickness, 20f );
        Sample( app, 120, 0 );
        Release( app, 120 );
        Assert.Equal( new float[] { 1, .25f }, Stroke( app ).Pressure!.Value );
        Assert.Equal( 6, Stroke( app ).Style.Width );

        app.ApplyConfiguration( app.State.Config with { Tablet = new( ) { MinimumWidth = 100 } } );
        Press( app, .1f );
        for ( var index = 1; index <= 8; index++ )
        {
            Sample( app, 100 + index * 2, .1f );
        }

        Release( app, 116 );
        var stroke = Assert.IsType<StrokeShape>( app.State.Scene.Shapes[^1] );
        Assert.Equal( 9, stroke.Points.Length );
        Assert.All( stroke.Pressure!.Value, value => Assert.Equal( 1, value ) );
    }

    [Fact]
    public void StationaryPressureKeepsTheFirstPeakThenReplacesTheEndpointWithoutMovingItsAnchor( )
    {
        var app = Create( );
        Press( app, .2f );
        Sample( app, 100.5f, .8f );
        Sample( app, 100.5f, .1f );
        Assert.Equal( .85f, Live( app ).PressureAt( 0 ), 5 );
        Assert.Equal( new Point2( 0, 0 ), Live( app ).PointAt( 0 ) );

        Sample( app, 101, .1f );
        var before = Live( app );
        Sample( app, 101.5f, .9f );
        Sample( app, 101.5f, .2f );
        var after = Live( app );
        Assert.Equal( 2, after.Count );
        Assert.Equal( new Point2( 1, 0 ), after.PointAt( 1 ) );
        Assert.Equal( .4f, after.PressureAt( 1 ), 5 );
        Assert.Equal( .325f, before.PressureAt( 1 ), 5 );

        Sample( app, 102, .3f );
        Assert.Equal( 3, Live( app ).Count );
        Release( app, 102 );
        var samples = Stroke( app ).Pressure!.Value;
        Assert.Equal( .85f, samples[0], 5 );
        Assert.Equal( .4f, samples[1], 5 );
        Assert.Equal( .475f, samples[2], 5 );
    }

    [Theory]
    [InlineData( 31, 0 )]
    [InlineData( 32, 0 )]
    [InlineData( 33, 32 )]
    [InlineData( 64, 32 )]
    [InlineData( 65, 64 )]
    public void BlocksSealOnlyPointsWithASuccessorAndOldFramesStayImmutable( int count, int sealedCount )
    {
        var app = Create( );
        Press( app, .2f );
        for ( var index = 1; index < count; index++ )
        {
            Sample( app, 100 + index * 2, .8f );
        }

        var before = Live( app );
        Sample( app, 100 + (count - 1) * 2, .1f );
        var after = Live( app );
        Assert.Equal( sealedCount, after.Blocks?.Count ?? 0 );
        Assert.Equal( count, after.Count );
        Assert.Equal( .85f, before.PressureAt( count - 1 ), 5 );
        Assert.Equal( .325f, after.PressureAt( count - 1 ), 5 );
        Assert.Same( before.Blocks, after.Blocks );
    }

    [Fact]
    public void RecognitionProducesAShapeAndUndoRestoresEveryPressureSample( )
    {
        var app = Create( );
        app.Execute( CommandNames.ToggleShapePen );
        Press( app, 0 );
        for ( var index = 1; index <= 20; index++ )
        {
            Sample( app, 100 + index * 5, index / 20f );
        }

        Release( app, 200 );
        Assert.IsType<LineShape>( Assert.Single( app.State.Scene.Shapes ) );
        app.Execute( CommandNames.Undo );
        var ink = Stroke( app );
        Assert.Equal( 21, ink.Points.Length );
        Assert.Equal( .25f, ink.Pressure!.Value[0] );
        Assert.Equal( 1, ink.Pressure.Value[^1] );
        app.Execute( CommandNames.Redo );
        Assert.IsType<LineShape>( Assert.Single( app.State.Scene.Shapes ) );
    }

    private static InteractionController Create( int minimum = 25 ) => new(
        new AppConfig { Drawing = new( ) { SmoothingPasses = 0 }, Tablet = new( ) { MinimumWidth = minimum } },
        new ManualTimeProvider( ), new TestTextLayout( ), new( 800, 600 ) );

    private static void Press( InteractionController app, float? pressure ) =>
        app.Handle( new PointerButton( 1, new( 100, 200 ), MouseButton.Left, true, Modifiers.None ) { Pressure = pressure } );

    private static void Sample( InteractionController app, float x, float pressure ) =>
        app.Handle( new PointerMoved( 2, new( x, 200 ), PointerButtons.Left, Modifiers.None ) { Pressure = pressure } );

    private static void Release( InteractionController app, float x ) =>
        app.Handle( new PointerButton( 3, new( x, 200 ), MouseButton.Left, false, Modifiers.None ) );

    private static StrokeShape Stroke( InteractionController app ) => Assert.IsType<StrokeShape>( Assert.Single( app.State.Scene.Shapes ) );

    private static InkVisual Live( InteractionController app ) => Assert.Single( app
        .Build( )
        .Select( node => node.Payload )
        .OfType<InkVisual>( ) );
}
