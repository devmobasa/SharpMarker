using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class TouchRecognitionRoutingTests
{
    [Theory]
    [InlineData( 0 )]
    [InlineData( 60 )]
    [InlineData( 119 )]
    public void JoiningRetractsThePressWithoutHistoryOrPreview( int milliseconds )
    {
        var touch = new TouchViewDriver( );
        var session = touch.App.State.Session;
        touch.Down( 1, 300 );
        Assert.True( touch.App.State.HasPreview );
        touch.Scenario.Wait( milliseconds );
        touch.Down( 2, 500 );

        Assert.False( touch.App.State.HasPreview );
        Assert.Same( session, touch.App.State.Session );
        Assert.Null( touch.App.Router.Captured );
        Assert.False( touch.App.Router.ButtonsHeld );
    }

    [Theory]
    [InlineData( 121, 0 )]
    [InlineData( 120, 0 )]
    [InlineData( 0, 9 )]
    public void LateOrMovedPressKeepsDrawingAndIgnoresTheSecondFinger( int milliseconds, int travel )
    {
        var touch = new TouchViewDriver( );
        touch.Down( 1, 300 );
        touch.MoveOne( 1, 300 + travel, 300, travel );
        touch.Scenario.Wait( milliseconds );
        touch.Down( 2, 500 );
        touch.MoveOne( 1, 360, 340, 72 );
        touch.Up( 1, 360, 340 );

        Assert.Single( touch.Scenario.Scene.Shapes );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
    }

    [Theory]
    [InlineData( Tool.Callout )]
    [InlineData( Tool.Select )]
    [InlineData( Tool.Text )]
    [InlineData( Tool.Polygon )]
    public void DeferredToolsActOnceOnLiftAndNeverOnJoin( Tool tool )
    {
        var session = Session.Create( );
        var tools = session.Tools with { CurrentTool = tool, Polygon = session.Tools.Polygon with { Kind = PolygonGeneratorKind.Freeform } };
        session = session with { Tools = tools };
        var tap = new TouchViewDriver( session: session );
        var before = tap.App.State.Session;
        tap.Down( 1, 300 );
        Assert.Same( before, tap.App.State.Session );
        Assert.Null( tap.App.Router.Captured );
        tap.Up( 1, 300 );
        Assert.Equal( 1, tap.App.State.Presses );

        if ( tool == Tool.Callout )
        {
            Assert.Single( tap.Scenario.Scene.Shapes );
        }
        else if ( tool == Tool.Text )
        {
            Assert.Contains( "text", tap.Scenario.Surfaces );
        }
        else if ( tool == Tool.Polygon )
        {
            Assert.True( TouchPressPolicyTests.Canvas( tap.Scenario ).HasFreeformDraft );
        }

        var join = new TouchViewDriver( session: session );
        before = join.App.State.Session;
        join.Join( );
        join.Up( 1, 300 );
        join.Up( 2, 500 );
        Assert.Same( before, join.App.State.Session );
        Assert.Equal( 0, join.App.State.Presses );
        Assert.False( join.App.HasGesture );
        Assert.False( TouchPressPolicyTests.Canvas( join.Scenario ).HasFreeformDraft );
        Assert.DoesNotContain( "text", join.Scenario.Surfaces );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void DeferredDeliveryUsesTheOriginalPointAndTimeAtSlopOrLift( bool deadline )
    {
        var session = Session.Create( );
        session = session with { Tools = session.Tools with { CurrentTool = Tool.Callout } };
        var touch = new TouchViewDriver( session: session );
        touch.Down( 1, 300 );
        Assert.InRange( touch.App.NextDelay( )!.Value.TotalMilliseconds, 0, 200 );
        if ( deadline )
        {
            touch.Scenario.Advance( 120 );
            Assert.Empty( touch.Scenario.Scene.Shapes );
            touch.Up( 1, 300 );
        }
        else
        {
            touch.MoveOne( 1, 309, 300, 9 );
        }

        var placed = Assert.Single( touch.Scenario.Scene.Shapes );
        Assert.Equal( new Point2( 300, 300 ), placed.Placement.Origin );
        Assert.Equal( 1, touch.App.State.Presses );
        touch.Up( 1, 309 );
        Assert.Single( touch.Scenario.Scene.Shapes );
    }

    [Fact]
    public void AModalOpeningAndClosingStillDropsTheDeferredPress( )
    {
        var touch = new TouchViewDriver( );
        touch.Scenario.Command( CommandNames.EnterCalloutMode );
        touch.Down( 1, 300 );
        touch.Scenario.Command( CommandNames.ToggleHelp );
        touch.Scenario.Key( TestKeys.Escape );
        touch.Up( 1, 300 );
        Assert.Empty( touch.Scenario.Scene.Shapes );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void QuickSelectionClearsOnlyWhenTheDeferredPressIsDelivered( bool join )
    {
        var touch = new TouchViewDriver( options: new( true, TwoFingerTapUndo: false ) );
        touch.Scenario.Press( 200, 300 ).Move( 260, 340 ).Release( );
        touch.Scenario.Press( 220, 313, Modifiers.Alt ).Release( Modifiers.Alt );
        var selection = touch.App.State.Selection;
        Assert.NotEmpty( selection );
        touch.Down( 1, 300 );
        Assert.Equal( selection, touch.App.State.Selection );
        if ( join )
        {
            touch.Down( 2, 500 );
        }

        touch.Up( 1, 300 );
        touch.Up( 2, 500 );
        Assert.Equal( join ? selection.Length : 0, touch.App.State.Selection.Length );
    }

    [Fact]
    public void GesturesOffKeepImmediateCalloutAndTheOriginalAdapter( )
    {
        var touch = new TouchViewDriver( );
        touch.App.ApplyConfiguration( touch.App.State.Config with { Touch = new( ) { Gestures = false } } );
        touch.Scenario.Command( CommandNames.EnterCalloutMode );
        touch.Down( 1, 300 );
        Assert.Single( touch.Scenario.Scene.Shapes );
        touch.Down( 2, 500 );
        touch.Move( 200, 600 );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
        touch.Up( 1, 200 );
        Assert.Single( touch.Scenario.Scene.Shapes );
    }

    [Fact]
    public void DifferentOriginSurfacesNeverJoin( )
    {
        var touch = new TouchViewDriver( );
        touch.Down( 1, 300 );
        touch.Down( 2, 500, surface: 84 );
        touch.MoveOne( 1, 320, 320, 28 );
        touch.Up( 1, 320, 320 );
        Assert.Single( touch.Scenario.Scene.Shapes );
        Assert.Equal( 1, touch.App.State.Viewport.Zoom );
    }

    [Fact]
    public void EightPixelsStillJoinsAndAChangedSceneDropsADeferredPress( )
    {
        var touch = new TouchViewDriver( );
        touch.Down( 1, 300 );
        touch.MoveOne( 1, 308, 300, 8 );
        touch.Down( 2, 500 );
        Assert.False( touch.App.State.HasPreview );
        Assert.Null( touch.App.Router.Captured );

        touch = new( );
        touch.Scenario.Command( CommandNames.EnterCalloutMode );
        touch.Down( 1, 300 );
        touch.Scenario.Command( CommandNames.NewScene );
        touch.Scenario.Command( CommandNames.PreviousScene );
        touch.Up( 1, 300 );
        Assert.All( touch.App.State.Session.Document.Scenes, scene => Assert.Empty( scene.Shapes ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SelectDefersItsHitUntilLiftAndAJoinLeavesTheSelectionAlone( bool join )
    {
        var touch = new TouchViewDriver( );
        touch.Scenario.Press( 200, 300 ).Move( 260, 340 ).Release( ).Command( CommandNames.EnterSelectMode );
        touch.Down( 1, 220, 313 );
        Assert.Empty( touch.App.State.Selection );
        if ( join )
        {
            touch.Down( 2, 420, 313 );
        }

        touch.Up( 1, 220, 313 );
        touch.Up( 2, 420, 313 );
        Assert.Equal( join ? 0 : 1, touch.App.State.Selection.Length );
    }
}
