using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ViewGestureTests
{
    [Fact]
    public void WheelAndKeyboardViewChangesSettleAfterAnIdleDeadline( )
    {
        var scenario = Scenario
            .Start( )
            .Move( 400, 300 )
            .Scroll( 1, Modifiers.Ctrl | Modifiers.Alt );

        Assert.True( scenario.App.IsViewGestureActive );
        scenario
            .Advance( 100 )
            .Scroll( 1, Modifiers.Ctrl | Modifiers.Alt )
            .Advance( 100 );

        Assert.True( scenario.App.IsViewGestureActive );
        scenario.Advance( 60 );
        Assert.False( scenario.App.IsViewGestureActive );
        scenario.Command( CommandNames.ZoomIn );
        Assert.True( scenario.App.IsViewGestureActive );
        scenario.Advance( 160 );
        Assert.False( scenario.App.IsViewGestureActive );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void HeldMiddlePanStaysTransientUntilReleaseOrFocusLoss( bool lostFocus )
    {
        var scenario = Scenario
            .Start( )
            .Command( CommandNames.ZoomIn )
            .Advance( 160 );

        scenario
            .Press( 400, 300, button: MouseButton.Middle )
            .Move( 380, 280 )
            .Advance( 500 );

        Assert.True( scenario.App.IsViewGestureActive );
        if ( lostFocus )
        {
            scenario.Send( new FocusChanged( 1, true, true, false ) );
        }
        else
        {
            scenario.Release( button: MouseButton.Middle );
        }

        Assert.False( scenario.App.IsViewGestureActive );
    }

    [Fact]
    public void BuildingZoomedSelectionChromeDoesNotRescanTenThousandSelectedShapes( )
    {
        static long Measure( int count )
        {
            var session = Session.Create( );
            var style = session.Tools.StyleFor( Tool.Pen );
            var shapes = Enumerable
                .Range( 0, count )
                .Select( index => ( Shape ) new RectangleShape
                {
                    Id = ShapeId.New( ),
                    Placement = new( new( 200 + index % 100, 200 + index / 100 ), 0 ),
                    Style = style,
                    Size = new( 10, 10 )
                } )
                .ToImmutableArray( );

            session = session with
            {
                Document = session.Document with
                {
                    Scenes = [session.Document.Scenes[0] with { Shapes = shapes, Background = new BoardBackground( new( 250, 250, 250 ) ) }]
                }
            };

            var scenario = Scenario
                .Start( session: session )
                .Move( 5, 599 )
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectAllObjects )
                .Command( CommandNames.ZoomIn );

            Assert.Equal( count, scenario.App.State.Selection.Length );
            scenario.App.Build( );
            for ( var index = 0; index < 8; index++ )
            {
                scenario.Scroll( index % 2 == 0 ? 1 : -1, Modifiers.Ctrl | Modifiers.Alt );
                scenario.App.Build( );
            }

            var start = GC.GetAllocatedBytesForCurrentThread( );
            for ( var index = 0; index < 10; index++ )
            {
                var before = scenario.App.State.Viewport.Zoom;
                scenario.Scroll( index % 2 == 0 ? 1 : -1, Modifiers.Ctrl | Modifiers.Alt );
                Assert.NotEqual( before, scenario.App.State.Viewport.Zoom );
                scenario.App.Build( );
            }

            return GC.GetAllocatedBytesForCurrentThread( ) - start;
        }

        Assert.InRange( Measure( 10_000 ) - Measure( 10 ), long.MinValue, 64 * 1024 );
    }

    [Fact]
    public void ExplicitSharpFrameSettlesAnActiveViewImmediately( )
    {
        var scenario = Scenario
            .Start( )
            .Command( CommandNames.ZoomIn );

        Assert.True( scenario.App.IsViewGestureActive );
        scenario.App.SettleView( );
        Assert.False( scenario.App.IsViewGestureActive );
    }
}
