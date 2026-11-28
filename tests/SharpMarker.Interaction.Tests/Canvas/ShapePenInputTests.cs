using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ShapePenInputTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void KeptInkHasExactlyTheNormalPensSmoothingAndSimplification( bool recognized )
    {
        var normal = Scenario.Start( );
        var smart = Scenario
            .Start( )
            .Key( TestKeys.S );

        if ( recognized )
        {
            DrawPath( normal )
                .Release( );

            DrawPath( smart )
                .Release( )
                .Command( CommandNames.Undo );
        }
        else
        {
            foreach ( var s in new[] { normal, smart } )
            {
                s.Press( 250, 300 );
                for ( var index = 1; index <= 80; index++ )
                {
                    s.Move( 250 + index * 2, 300 + 20 * MathF.Sin( index / 3f ) );
                }

                s.Release( );
            }
        }

        var expected = Assert.IsType<StrokeShape>( Assert.Single( normal.Scene.Shapes ) );
        var actual = Assert.IsType<StrokeShape>( Assert.Single( smart.Scene.Shapes ) );
        Assert.Equal( expected.Points, actual.Points );
        Assert.Equal( expected.Style, actual.Style );
        Assert.Equal( expected.Placement, actual.Placement );
    }

    [Fact]
    public void ShapePenOffersFillAndClosedRecognitionKeepsTheChosenFill( )
    {
        var s = Scenario
            .Start( )
            .Key( TestKeys.S );

        var fill = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:fill" ).Bounds.Center;

        s
            .Press( fill.X, fill.Y )
            .Release( );

        DrawPath( s )
            .Release( );

        var circle = Assert.IsType<EllipseShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( circle.Style.Stroke, circle.Style.Fill );
    }

    [Fact]
    public void ShapePenPreviewAndTwoUndosRestoreTheInkThenRemoveIt( )
    {
        var s = DrawCircle( );
        var frame = s.App.Build( );
        var ink = Assert.IsType<InkVisual>( frame.Single( node => node.Payload is InkVisual )
            .Payload );

        Assert.Equal( 0.3f, ink.Prototype.Style.Opacity );
        var visual = Assert.IsType<RecognizedShapeVisual>( frame.Single( node => node.Key.Owner == "shape-recognition" )
            .Payload );

        var preview = Assert.IsType<EllipseShape>( visual.Shape );
        s.Release( );
        var circle = Assert.IsType<EllipseShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( preview, circle );
        Assert.Equal( 2, s.UndoCount );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "recognition-chip" );
        s.Command( CommandNames.Undo );
        var restored = Assert.IsType<StrokeShape>( Assert.Single( s.Scene.Shapes ) );
        Assert.Equal( circle.Id, restored.Id );
        Assert.True( restored.Points.Length > 8 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "recognition-chip" );
        s.Command( CommandNames.Undo );
        Assert.Empty( s.Scene.Shapes );
    }

    [Fact]
    public void PaletteEscapeWinsWhileARecognitionChipIsVisibleAndTheChipExpires( )
    {
        var s = DrawCircle( )
            .Release( )
            .Command( CommandNames.OpenCommandPalette )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Single( s.Scene.Shapes );
        Assert.Contains( s.App.Build( ), node => node.Key.Owner == "recognition-chip" );
        s.Advance( 1501 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "recognition-chip" );
    }

    [Fact]
    public void TheChipFadesAndGoesWithoutInput( )
    {
        // The owner loop sends a tick only once a deadline is due, so each wake must stay due until a tick takes it.
        var s = DrawPath( Scenario
                .Start( Scenario.StillToolbar( ) )
                .Key( TestKeys.S ) )
            .Release( )
            .Wait( 1110 );

        Assert.Equal( TimeSpan.Zero, s.App.NextDelay( ) );
        s.Advance( 0 );
        Assert.Equal( TimeSpan.FromMilliseconds( 10 ), s.App.NextDelay( ) );

        // Its time is up at 1500 ms, but it still asks for the frame that removes it.
        s.Wait( 400 );
        Assert.DoesNotContain( s.App.Build( ), node => node.Key.Owner == "recognition-chip" );
        Assert.Equal( TimeSpan.Zero, s.App.NextDelay( ) );
        s.Advance( 0 );
        Assert.Null( s.App.NextDelay( ) );
    }

    [Fact]
    public void TheToolbarButtonChoosesShapePenAndSAgainReturnsToThePen( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterPenMode );

        var button = s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:tool.shape-pen" ).Bounds.Center;

        s
            .Press( button.X, button.Y )
            .Release( );

        Assert.Equal( Tool.ShapePen, s.App.State.Session.Tools.CurrentTool );
        Assert.True( s
            .App.Build( )
            .Single( node => node.Key.Owner == "toolbar:tool.shape-pen" )
            .Payload is WidgetVisual { Pressed: true } or WidgetVisual { Checked: true } );

        DrawPath( s );
        s.Release( );
        Assert.IsType<EllipseShape>( Assert.Single( s.Scene.Shapes ) );
        s.Key( TestKeys.S );
        Assert.Equal( Tool.Pen, s.App.State.Session.Tools.CurrentTool );
        DrawPath( s );
        s.Release( );
        Assert.IsType<StrokeShape>( s.Scene.Shapes[1] );
    }

    [Fact]
    public void OpeningHelpDuringRecognitionDoesNotTurnItsEscapeIntoCanvasUndo( )
    {
        var s = DrawCircle( )
            .Release( )
            .Command( CommandNames.ToggleHelp )
            .Key( TestKeys.Escape );

        Assert.DoesNotContain( TestSurfaceNames.Help, s.Surfaces );
        Assert.Equal( 2, s.UndoCount );
    }

    private static Scenario DrawCircle( ) => DrawPath( Scenario
        .Start( )
        .Key( TestKeys.S ) );

    private static Scenario DrawPath( Scenario s )
    {
        s.Press( 460, 300 );
        for ( var index = 1; index <= 96; index++ )
        {
            var angle = Math.Tau * index / 96;
            s.Move( ( float ) (400 + 60 * Math.Cos( angle )), ( float ) (300 + 60 * Math.Sin( angle )) );
        }

        return s;
    }
}
