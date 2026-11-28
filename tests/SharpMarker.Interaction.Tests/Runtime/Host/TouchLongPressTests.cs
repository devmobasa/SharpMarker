using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Presentation;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchLongPressTests
{
    [Theory]
    [InlineData( Tool.Select )]
    [InlineData( Tool.Text )]
    [InlineData( Tool.Callout )]
    [InlineData( Tool.Polygon )]
    public void EveryDeferredToolOpensOnlyOnLiftWithoutItsOwnTapAction( Tool tool )
    {
        var session = Session.Create( );
        session = session with { Tools = session.Tools with { CurrentTool = tool, Polygon = new( PolygonGeneratorKind.Freeform ) } };
        var touch = new TouchViewDriver( board: false, session: session );
        touch.Down( 1, 300 );
        touch.Scenario.Advance( 500 );

        Assert.DoesNotContain( "menu", touch.Scenario.Surfaces );
        Assert.DoesNotContain( "text", touch.Scenario.Surfaces );
        Assert.Empty( touch.Scenario.Scene.Shapes );
        Assert.False( TouchPressPolicyTests.Canvas( touch.Scenario ).HasFreeformDraft );
        Assert.Same( session, touch.Scenario.Session );
        touch.Up( 1, 300 );

        Assert.Contains( "menu", touch.Scenario.Surfaces );
        Assert.DoesNotContain( "text", touch.Scenario.Surfaces );
        Assert.Empty( touch.Scenario.Scene.Shapes );
        Assert.False( TouchPressPolicyTests.Canvas( touch.Scenario ).HasFreeformDraft );
        Assert.Null( touch.App.Router.Captured );
        Assert.False( touch.App.Router.ButtonsHeld );
        Assert.DoesNotContain( touch.App.Build( ), node => node.Payload is LongPressVisual );
    }

    [Theory]
    [InlineData( 240, 220, false )]
    [InlineData( 240, 220, true )]
    [InlineData( 600, 430, false )]
    [InlineData( 793, 500, false )]
    public void TheLiftUsesRightClickSelectionAndMenuPlacement( float x, float y, bool selected )
    {
        var seed = Scenario.StartCanvas( );
        seed
            .Press( 200, 200 )
            .Move( 280, 240 )
            .Release( );

        seed
            .Press( 400, 200 )
            .Move( 480, 240 )
            .Release( );

        seed.Command( CommandNames.EnterSelectMode );
        var session = seed.Session;
        var touch = new TouchViewDriver( board: false, session: session );
        var right = Scenario.StartCanvas( session: session );
        if ( selected )
        {
            touch.Scenario.Command( CommandNames.SelectAllObjects );
            right.Command( CommandNames.SelectAllObjects );
        }

        Assert.Equal( TouchPressPolicy.Deferred, touch.App.ClassifyTouchPress( new( x - 4, y ), Modifiers.None ) );
        touch.Down( 1, x - 4, y );
        var selection = touch.App.State.Selection;
        touch.Scenario.Advance( 500 );
        Assert.Equal( selection, touch.App.State.Selection );
        touch.Up( 1, x, y );
        right
            .Press( x, y, button: MouseButton.Right )
            .Release( button: MouseButton.Right );

        touch.App.SettleVisualTransitions( );
        right.App.SettleVisualTransitions( );

        Assert.Equal( right.App.State.Selection, touch.App.State.Selection );
        Assert.Equal( Menu( right ), Menu( touch.Scenario ) );
        Assert.Equal( session.Document, touch.Scenario.Session.Document );
    }

    [Fact]
    public void MovingAfterTheFullRingBecomesASelectDragFromTheOriginalPoint( )
    {
        var seed = Scenario.StartCanvas( );
        seed
            .Press( 200, 200 )
            .Move( 280, 240 )
            .Release( );

        seed.Command( CommandNames.EnterSelectMode );
        var touch = new TouchViewDriver( session: seed.Session, board: false );
        var ordinary = Scenario.StartCanvas( session: seed.Session );
        touch.Down( 1, 240, 220 );
        touch.Scenario.Advance( 500 );
        Assert.Contains( touch.App.Build( ), node => node.Payload is LongPressVisual { Progress: 1 } );
        touch.MoveOne( 1, 270, 250, 43 );
        Assert.DoesNotContain( touch.App.Build( ), node => node.Payload is LongPressVisual );
        touch.Up( 1, 270, 250 );
        ordinary
            .Press( 240, 220 )
            .Move( 270, 250 )
            .Release( );

        Assert.Equal( ordinary.Scene.Shapes.ToArray( ), touch.Scenario.Scene.Shapes.ToArray( ) );
        Assert.Equal( new Point2( 230, 230 ), Assert.Single( touch.Scenario.Scene.Shapes ).Placement.Origin );
        Assert.Equal( ordinary.App.State.Selection, touch.App.State.Selection );
        Assert.DoesNotContain( "menu", touch.Scenario.Surfaces );
    }

    [Theory]
    [InlineData( Tool.Pen )]
    [InlineData( Tool.Rectangle )]
    [InlineData( Tool.Callout )]
    [InlineData( Tool.Text )]
    [InlineData( Tool.Select )]
    [InlineData( Tool.Eraser )]
    [InlineData( Tool.Polygon )]
    [InlineData( Tool.Highlighter )]
    [InlineData( Tool.Line )]
    [InlineData( Tool.Arrow )]
    [InlineData( Tool.Ellipse )]
    [InlineData( Tool.Laser )]
    [InlineData( Tool.Spotlight )]
    [InlineData( Tool.ClickHighlights )]
    [InlineData( Tool.Image )]
    [InlineData( Tool.ShapePen )]
    [InlineData( Tool.Redaction )]
    [InlineData( Tool.Stamp )]
    public void NeverDrawingOffersTheMenuForEveryToolWithoutMovingTheBoard( Tool tool )
    {
        var session = Session.Create( );
        session = session with { Tools = session.Tools with { CurrentTool = tool } };
        var touch = new TouchViewDriver( session: session, options: new( true, OneFingerMovesView: true ) );
        var view = touch.App.State.Viewport;
        touch.Down( 1, 300 );
        touch.Scenario.Advance( 500 );
        touch.Up( 1, 300 );

        Assert.Contains( "menu", touch.Scenario.Surfaces );
        Assert.Empty( touch.Scenario.Scene.Shapes );
        Assert.Equal( view, touch.App.State.Viewport );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AStationaryProvisionalPenPressIsStillADotWithGesturesOnOrOff( bool gestures )
    {
        var touch = new TouchViewDriver( options: new( gestures ) );
        touch.Down( 1, 300 );
        touch.Scenario.Advance( 600 );
        Assert.DoesNotContain( touch.App.Build( ), node => node.Payload is LongPressVisual );
        touch.Up( 1, 300 );

        Assert.Single( touch.Scenario.Scene.Shapes );
        Assert.DoesNotContain( "menu", touch.Scenario.Surfaces );
    }

    [Fact]
    public void NeverDrawingStillAcceptsALatePinchAfterTheRingWasFull( )
    {
        var touch = new TouchViewDriver( options: new( true, OneFingerMovesView: true ) );
        touch.Down( 1, 300 );
        touch.Scenario.Advance( 500 );
        Assert.Contains( touch.App.Build( ), node => node.Payload is LongPressVisual { Progress: 1 } );
        touch.Down( 2, 500 );
        Assert.DoesNotContain( touch.App.Build( ), node => node.Payload is LongPressVisual );
        touch.Move( 280, 520 );
        Assert.Equal( 1.2f, touch.App.State.Viewport.Zoom );
        touch.Up( 1, 280 );
        touch.Up( 2, 520 );

        Assert.DoesNotContain( "menu", touch.Scenario.Surfaces );
        Assert.Empty( touch.Scenario.Scene.Shapes );
    }

    [Theory]
    [InlineData( "escape" )]
    [InlineData( "focus" )]
    [InlineData( "modal" )]
    [InlineData( "page" )]
    [InlineData( "hide" )]
    [InlineData( "resize" )]
    public void LosingTheSequenceRetiresTheRingAndPendingToolAction( string ending )
    {
        var touch = new TouchViewDriver( );
        touch.Scenario.Command( CommandNames.EnterCalloutMode );
        touch.Down( 1, 300 );
        touch.Scenario.Advance( 500 );
        switch ( ending )
        {
            case "escape":
                touch.Scenario.Key( "Escape" );

                break;
            case "focus":
                touch.Scenario.Send( new FocusChanged( touch.App.State.Clock.Timestamp, true, true, false ) );

                break;
            case "modal":
                touch.Scenario
                    .Command( CommandNames.ToggleHelp )
                    .Key( "Escape" );

                break;
            case "page":
                touch.Scenario.Command( CommandNames.NewScene );

                break;
            case "hide":
                touch.App.Suspend( );

                break;
            case "resize":
                touch.App.ResizeViewport( new( 900, 600 ) );

                break;
        }

        touch.Up( 1, 300 );
        Assert.DoesNotContain( touch.App.Build( ), node => node.Payload is LongPressVisual );
        Assert.DoesNotContain( "menu", touch.Scenario.Surfaces );
        Assert.Empty( touch.Scenario.Scene.Shapes );
        Assert.False( touch.App.Router.ButtonsHeld );
    }

    private static DisplayNode[] Menu( Scenario scenario ) => scenario.App
        .Build( )
        .Where( node => node.Key.Owner.StartsWith( "menu", StringComparison.Ordinal ) )
        .ToArray( );
}
